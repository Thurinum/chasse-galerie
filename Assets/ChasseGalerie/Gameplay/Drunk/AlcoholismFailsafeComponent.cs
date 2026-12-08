using UnityEngine;
using Zenject;

namespace ChasseGalerie.Gameplay
{
    [DisallowMultipleComponent]
    [AddComponentMenu("Chasse Galerie/Gameplay/Alcoholism Failsafe")]
    public sealed class AlcoholismFailsafeComponent : MonoBehaviour
    {
        [Inject] private AlcoholismConfig _config;
        [Inject] private DiContainer _container;

        [Tooltip("Canoe the bottle belongs to.")]
        [SerializeField] private Transform canoe;

        [Tooltip("Point inside the canoe where the bottle starts and where replacements spawn.")]
        [SerializeField] private Transform spawnPoint;

        [Tooltip("Bottle prefab used to spawn a replacement.")]
        [SerializeField] private GameObject bottlePrefab;

        [Tooltip("Bottle already placed in the scene. Tracked from the start.")]
        [SerializeField] private BeerBottle initialBottle;

        private BeerBottle _current;
        private float _overboardTime;
        private float _uprightTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ResetOnPlayModeEnter()
        {
            var failsafes = FindObjectsByType<AlcoholismFailsafeComponent>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            foreach (var failsafe in failsafes)
                failsafe.Restart();
        }

        private void Start()
        {
            if (canoe == null)
                ResolveReferences();

            _current = initialBottle;
        }

        private void ResolveReferences()
        {
            if (initialBottle == null)
                initialBottle = FindFirstObjectByType<BeerBottle>();

            if (canoe == null && initialBottle != null)
                canoe = initialBottle.transform.parent;

            if (canoe == null)
                canoe = GameObject.Find("Canoe")?.transform;
        }

        public void Restart()
        {
            ResolveReferences();

            _overboardTime = 0f;
            _uprightTime = 0f;
            _current = null;

            var bottles = FindObjectsByType<BeerBottle>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            foreach (var bottle in bottles)
            {
                if (_current == null)
                {
                    _current = bottle;
                    PlaceBottle(bottle);
                    continue;
                }

                Destroy(bottle.gameObject);
            }

            if (_current == null)
                Spawn();
        }

        private void Update()
        {
            if (canoe == null)
                return;

            if (_current != null)
                TrackBottle();
            else
                TryRespawn();
        }

        private void TrackBottle()
        {
            if (!_current.IsHeld && IsOverboard(_current))
                _overboardTime += Time.deltaTime;
            else
                _overboardTime = 0f;

            if (_overboardTime < _config.OverboardRemoveDelay)
                return;

            _overboardTime = 0f;
            Destroy(_current.gameObject);
            _current = null;
        }

        private bool IsOverboard(BeerBottle bottle)
        {
            var position = bottle.transform.position;

            if (position.y < canoe.position.y - _config.OverboardDrop)
                return true;

            return (position - canoe.position).sqrMagnitude >
                   _config.OverboardDistance * _config.OverboardDistance;
        }

        private void TryRespawn()
        {
            if (spawnPoint == null || bottlePrefab == null)
                return;

            var upright = Vector3.Dot(canoe.up, Vector3.up) >=
                          Mathf.Cos(_config.RespawnUprightAngle * Mathf.Deg2Rad);

            _uprightTime = upright ? _uprightTime + Time.deltaTime : 0f;

            if (_uprightTime < _config.RespawnDelay)
                return;

            Spawn();
        }

        private void Spawn()
        {
            if (spawnPoint == null || bottlePrefab == null)
                return;

            _uprightTime = 0f;
            _overboardTime = 0f;

            _current = _container.InstantiatePrefabForComponent<BeerBottle>(
                bottlePrefab,
                spawnPoint.position,
                spawnPoint.rotation,
                canoe);

            if (_current != null)
                _current.SetCanoe(canoe);
        }

        private void PlaceBottle(BeerBottle bottle)
        {
            if (spawnPoint == null)
                return;

            bottle.SetCanoe(canoe);
            bottle.PlaceAt(spawnPoint.position, spawnPoint.rotation);
        }
    }
}

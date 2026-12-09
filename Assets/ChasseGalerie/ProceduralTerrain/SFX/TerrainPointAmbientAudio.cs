using System.Collections.Generic;
using UnityEngine;

namespace ChasseGalerie.ProceduralTerrain
{
    [DisallowMultipleComponent]
    public sealed class TerrainPointAmbientAudio : MonoBehaviour
    {
        const float REFRESH_INTERVAL = 0.25f;
        const float KEY_EPSILON_SQ = 0.04f;
        const float FADE_SPEED = 2f;

        struct Candidate
        {
            public TerrainPointDefinition Definition;
            public Vector3 Key;
            public float SqrDistance;
        }

        [SerializeField] ProceduralTerrainWorld world;
        [Tooltip("Defaults to the world viewer.")]
        [SerializeField] Transform listener;
        [SerializeField, Min(10f)] float searchRadius = 200f;
        [SerializeField, Range(1, 8)] int maxVoices = 3;

        readonly List<TerrainPointHit> _hits = new List<TerrainPointHit>();
        readonly List<Candidate> _candidates = new List<Candidate>();
        readonly List<Candidate> _pending = new List<Candidate>();
        AudioSource[] _sources;
        Vector3[] _keys;
        float[] _targetVolumes;
        bool[] _active;
        bool[] _claimed;
        float _nextRefresh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            ProceduralTerrainWorld found = FindFirstObjectByType<ProceduralTerrainWorld>();
            if (found == null || FindFirstObjectByType<TerrainPointAmbientAudio>() != null) { return; }

            TerrainPointAmbientAudio audio = found.gameObject.AddComponent<TerrainPointAmbientAudio>();
            audio.world = found;
        }

        void Awake()
        {
            _sources = new AudioSource[maxVoices];
            _keys = new Vector3[maxVoices];
            _targetVolumes = new float[maxVoices];
            _active = new bool[maxVoices];
            _claimed = new bool[maxVoices];

            for (int i = 0; i < maxVoices; i++)
            {
                GameObject voice = new GameObject($"Ambient Voice {i}");
                voice.transform.SetParent(transform, false);

                AudioSource source = voice.AddComponent<AudioSource>();
                source.loop = true;
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 10f;
                source.dopplerLevel = 0f;
                _sources[i] = source;
            }
        }

        void Update()
        {
            if (world == null) return;

            if (listener == null) listener = world.Viewer;
            if (listener == null) return;


            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + REFRESH_INTERVAL;
                Refresh();
            }

            UpdateFades();
        }

        void Refresh()
        {
            Transform root = world.transform;
            Vector3 listenerLocal = root.InverseTransformPoint(listener.position);
            world.QueryPoints(
                new Bounds(listenerLocal, new Vector3(searchRadius * 2f, 100000f, searchRadius * 2f)),
                _hits);

            _candidates.Clear();
            for (int i = 0; i < _hits.Count; i++)
            {
                TerrainPoint point = _hits[i].Point;
                TerrainPointDefinition definition = point.Definition;
                if (definition == null || definition.AmbientClip == null) { continue; }

                Vector3 key = point.Position + point.Rotation * Vector3.Scale(definition.MeshCenter, point.Scale);
                float groundY = point.Position.y - definition.GroundOffset * point.Scale.y;
                key.y = groundY + definition.MeshHeight * point.Scale.y * definition.AmbientHeightRatio;

                float sqrDistance = (key - listenerLocal).sqrMagnitude;
                float range = definition.AmbientMaxDistance;
                if (sqrDistance > range * range) { continue; }

                _candidates.Add(new Candidate { Definition = definition, Key = key, SqrDistance = sqrDistance });
            }

            _candidates.Sort((a, b) => a.SqrDistance.CompareTo(b.SqrDistance));
            int count = Mathf.Min(_candidates.Count, _sources.Length);

            for (int s = 0; s < _claimed.Length; s++)
            {
                _claimed[s] = false;
            }

            _pending.Clear();
            for (int c = 0; c < count; c++)
            {
                int existing = FindVoice(_candidates[c].Key);
                if (existing >= 0) { _claimed[existing] = true; }
                else { _pending.Add(_candidates[c]); }
            }

            for (int s = 0; s < _active.Length; s++)
            {
                if (!_claimed[s]) { _active[s] = false; }
            }

            for (int p = 0; p < _pending.Count; p++)
            {
                int free = FindFreeVoice();
                if (free < 0) { break; }
                Assign(free, _pending[p], root);
            }
        }

        int FindVoice(Vector3 key)
        {
            for (int s = 0; s < _sources.Length; s++)
            {
                if (_active[s] && (_keys[s] - key).sqrMagnitude < KEY_EPSILON_SQ) { return s; }
            }

            return -1;
        }

        int FindFreeVoice()
        {
            for (int s = 0; s < _sources.Length; s++)
            {
                if (!_active[s] && !_sources[s].isPlaying) { return s; }
            }

            return -1;
        }

        void Assign(int index, Candidate candidate, Transform root)
        {
            AudioSource source = _sources[index];
            TerrainPointDefinition definition = candidate.Definition;

            source.transform.position = root.TransformPoint(candidate.Key);
            source.clip = definition.AmbientClip;
            source.maxDistance = definition.AmbientMaxDistance;
            source.volume = 0f;

            // Random start offset so neighbouring bells do not toll in sync
            uint hash = DeterministicRandom.Hash(
                Mathf.RoundToInt(candidate.Key.x * 8f),
                Mathf.RoundToInt(candidate.Key.z * 8f),
                0x0B311u);
            source.time = (hash & 0xFFFFu) / 65535f * Mathf.Max(0f, source.clip.length - 0.01f);
            source.Play();

            _keys[index] = candidate.Key;
            _targetVolumes[index] = definition.AmbientVolume;
            _active[index] = true;
        }

        void UpdateFades()
        {
            for (int s = 0; s < _sources.Length; s++)
            {
                AudioSource source = _sources[s];
                float target = _active[s] ? _targetVolumes[s] : 0f;
                source.volume = Mathf.MoveTowards(source.volume, target, FADE_SPEED * Time.unscaledDeltaTime);

                if (!_active[s] && source.isPlaying && source.volume <= 0.001f) { source.Stop(); }
            }
        }
    }
}
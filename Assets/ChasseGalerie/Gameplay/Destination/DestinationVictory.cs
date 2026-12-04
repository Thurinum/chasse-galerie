using UnityEngine;

namespace ChasseGalerie.Gameplay
{
    [RequireComponent(typeof(DestinationGoal))]
    public sealed class DestinationVictory : MonoBehaviour
    {
        private DestinationGoal _goal;

        private void Awake()
        {
            _goal = GetComponent<DestinationGoal>();
        }

        private void OnEnable()
        {
            _goal.Reached += OnReached;
        }

        private void OnDisable()
        {
            _goal.Reached -= OnReached;
        }

        private void OnReached()
        {
            // À remplacer par une cutscene, etc.
            Debug.Log("Bravo!");
        }
    }
}
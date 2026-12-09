using UnityEngine.SceneManagement;

namespace ChasseGalerie.Gameplay
{
    public static class GameRestarter
    {
        public static void Restart()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
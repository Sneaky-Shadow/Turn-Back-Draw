using UnityEngine;
using UnityEngine.SceneManagement;

public class HowToPlay : MonoBehaviour
{
    public void MainMenuPressed()
    {
        SceneManager.LoadScene("MainMenu");
    }
}

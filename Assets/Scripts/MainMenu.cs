using UnityEngine;
using UnityEngine.SceneManagement;
public class MainMenu : MonoBehaviour
{
    public void Play()
    {
        SceneManager.LoadScene("Level 1");
    }

    public void HowToPlay()
    {
        SceneManager.LoadScene("How To Play");
    }
}

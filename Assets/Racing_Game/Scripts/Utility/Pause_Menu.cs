//______________________________________________
// ALIyerEdon
// https://assetstore.unity.com/publishers/23606
//______________________________________________

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ALIyerEdon;

namespace ALIyerEdon
{
    public class Pause_Menu : MonoBehaviour
    {
        public GameObject pauseMenu;
        public Text Loading;

        public string GarageScene = "Garage";

        [HideInInspector] public bool raceIsStarted = false;

        public void Pause()
        {
            if (raceIsStarted)
            {
                // Mute all audio using AudioListener
                AudioListener.pause = true;
                
                Time.timeScale = 0;
                pauseMenu.SetActive(true);
            }
        }

        public void Resume()
        {
            // Unmute all audio using AudioListener
            AudioListener.pause = false;
            
            Time.timeScale = FindObjectOfType<Race_Manager>().timeScale;
            pauseMenu.SetActive(false);
        }

        public void Restart()
        {
            // Unmute all audio before restarting
            AudioListener.pause = false;
            
            Time.timeScale = FindObjectOfType<Race_Manager>().timeScale;
            Loading.text = "Loading...";
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        }
        public void Exit()
        {
            // Unmute all audio before exiting
            AudioListener.pause = false;
            
            Time.timeScale = FindObjectOfType<Race_Manager>().timeScale;
            Loading.text = "Loading...";
            UnityEngine.SceneManagement.SceneManager.LoadScene(GarageScene);
        }
    }
}
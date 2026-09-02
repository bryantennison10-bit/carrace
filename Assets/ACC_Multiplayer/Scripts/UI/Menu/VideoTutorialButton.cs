using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Simple component to attach to a button for playing video tutorials
/// Finds or creates a VideoTutorialManager and triggers video playback
/// </summary>
[RequireComponent(typeof(Button))]
public class VideoTutorialButton : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Reference to the VideoTutorialManager (will auto-find if not set)")]
    [SerializeField] private VideoTutorialManager tutorialManager;
    
    private Button button;
    
    private void Awake()
    {
        button = GetComponent<Button>();
        button.onClick.AddListener(OnButtonClicked);
        
        // Auto-find VideoTutorialManager if not assigned
        if (tutorialManager == null)
        {
            tutorialManager = FindObjectOfType<VideoTutorialManager>();
            
            if (tutorialManager == null)
            {
                Debug.LogError("[VideoTutorialButton] No VideoTutorialManager found in scene! Please add one to the scene.");
            }
        }
    }
    
    private void OnButtonClicked()
    {
        if (tutorialManager != null)
        {
            tutorialManager.PlayVideoTutorial();
        }
        else
        {
            Debug.LogError("[VideoTutorialButton] VideoTutorialManager is not assigned!");
        }
    }
}

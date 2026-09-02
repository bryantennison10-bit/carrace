using UnityEngine;

/// <summary>
/// Cross-platform controller input helper.
/// Works with Xbox, PlayStation, and other controllers on Windows, Mac, and Linux.
/// </summary>
public static class CrossPlatformInput
{
    // Face buttons (A/Cross, B/Circle, X/Square, Y/Triangle)
    public static bool GetButtonSouth() // A (Xbox) / Cross (PS)
    {
        return Input.GetKeyDown(KeyCode.Joystick1Button0) ||
               Input.GetKeyDown(KeyCode.JoystickButton0);
    }

    public static bool GetButtonEast() // B (Xbox) / Circle (PS)
    {
        return Input.GetKeyDown(KeyCode.Joystick1Button1) ||
               Input.GetKeyDown(KeyCode.JoystickButton1);
    }

    public static bool GetButtonWest() // X (Xbox) / Square (PS)
    {
        return Input.GetKeyDown(KeyCode.Joystick1Button2) ||
               Input.GetKeyDown(KeyCode.JoystickButton2);
    }

    public static bool GetButtonNorth() // Y (Xbox) / Triangle (PS)
    {
        return Input.GetKeyDown(KeyCode.Joystick1Button3) ||
               Input.GetKeyDown(KeyCode.JoystickButton3);
    }

    // Shoulder buttons
    public static bool GetLeftShoulder() // LB (Xbox) / L1 (PS)
    {
        return Input.GetKeyDown(KeyCode.Joystick1Button4) ||
               Input.GetKeyDown(KeyCode.JoystickButton4);
    }

    public static bool GetRightShoulder() // RB (Xbox) / R1 (PS)
    {
        return Input.GetKeyDown(KeyCode.Joystick1Button5) ||
               Input.GetKeyDown(KeyCode.JoystickButton5);
    }

    // Special buttons
    public static bool GetSelectButton() // Back (Xbox) / Select (PS) / Share (PS4/5)
    {
        return Input.GetKeyDown(KeyCode.Joystick1Button6) ||
               Input.GetKeyDown(KeyCode.JoystickButton6) ||
               Input.GetKeyDown(KeyCode.Joystick1Button8); // Some controllers
    }

    public static bool GetStartButton() // Start (Xbox) / Start (PS) / Options (PS4/5)
    {
        return Input.GetKeyDown(KeyCode.Joystick1Button7) ||
               Input.GetKeyDown(KeyCode.JoystickButton7) ||
               Input.GetKeyDown(KeyCode.Joystick1Button9); // Some controllers
    }

    // Trigger buttons (for controllers without analog triggers)
    public static bool GetLeftTrigger() // LT (Xbox) / L2 (PS)
    {
        // Check both axis and button (some controllers map triggers to buttons)
        return Input.GetAxis("LT") > 0.5f ||
               Input.GetKeyDown(KeyCode.Joystick1Button6) ||
               Input.GetKeyDown(KeyCode.JoystickButton6);
    }

    public static bool GetRightTrigger() // RT (Xbox) / R2 (PS)
    {
        // Check both axis and button (some controllers map triggers to buttons)
        return Input.GetAxis("RT") > 0.5f ||
               Input.GetKeyDown(KeyCode.Joystick1Button7) ||
               Input.GetKeyDown(KeyCode.JoystickButton7);
    }

    // D-Pad (most controllers map D-Pad to axes, but some use buttons)
    public static bool GetDPadUp()
    {
        return Input.GetAxis("Vertical") > 0.5f ||
               Input.GetAxis("DPad Vertical") > 0.5f;
    }

    public static bool GetDPadDown()
    {
        return Input.GetAxis("Vertical") < -0.5f ||
               Input.GetAxis("DPad Vertical") < -0.5f;
    }

    public static bool GetDPadLeft()
    {
        return Input.GetAxis("Horizontal") < -0.5f ||
               Input.GetAxis("DPad Horizontal") < -0.5f;
    }

    public static bool GetDPadRight()
    {
        return Input.GetAxis("Horizontal") > 0.5f ||
               Input.GetAxis("DPad Horizontal") > 0.5f;
    }

    // Check if any controller button is pressed (useful for auto-selecting UI elements)
    public static bool IsAnyButtonPressed()
    {
        return GetButtonSouth() || GetButtonEast() || GetButtonWest() || GetButtonNorth() ||
               GetLeftShoulder() || GetRightShoulder() ||
               GetSelectButton() || GetStartButton();
    }

    // Check if a controller is actually connected
    public static bool IsControllerConnected()
    {
        string[] joystickNames = Input.GetJoystickNames();
        if (joystickNames == null || joystickNames.Length == 0)
            return false;

        // Check if any joystick name is not empty (empty names mean no controller)
        foreach (string name in joystickNames)
        {
            if (!string.IsNullOrEmpty(name))
                return true;
        }
        return false;
    }

    // Check if platform is Windows/Mac/Linux (standalone desktop builds)
    public static bool IsStandalonePlatform()
    {
        return Application.platform == RuntimePlatform.WindowsPlayer ||
               Application.platform == RuntimePlatform.WindowsEditor ||
               Application.platform == RuntimePlatform.OSXPlayer ||
               Application.platform == RuntimePlatform.OSXEditor ||
               Application.platform == RuntimePlatform.LinuxPlayer ||
               Application.platform == RuntimePlatform.LinuxEditor;
    }

    // Check if controller support should be active (controller connected AND on desktop platform)
    public static bool ShouldUseControllerUI()
    {
        return IsControllerConnected() && IsStandalonePlatform();
    }
}

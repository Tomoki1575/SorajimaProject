using UnityEngine;
using UnityEngine.InputSystem;

/// <summary> 最後に使われたのが、キーボードとゲームパッドのどちらかを調べる。画面に出すボタンの名前を変えるために使う </summary>
public static class InputDeviceChecker
{
    public static bool IsGamepad { get; private set; }

    /// <summary> 「調べる」ボタンの名前 </summary>
    public static string InteractButton => IsGamepad ? "Y" : "E";

    /// <summary> 毎フレーム呼ぶと、最後に触った方の機器に合わせて IsGamepad が変わる </summary>
    public static void Check()
    {
        // つないだだけで切り替わらないように、ボタンかスティックが実際に動いた時だけ変える
        Gamepad pad = Gamepad.current;
        if (pad != null && (pad.leftStick.ReadValue().magnitude > 0.5f || pad.rightStick.ReadValue().magnitude > 0.5f || IsButtonPressed(pad))) IsGamepad = true;
        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) IsGamepad = false;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) IsGamepad = false;
    }

    private static bool IsButtonPressed(Gamepad pad)
    {
        return pad.buttonSouth.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay() => IsGamepad = false;
}

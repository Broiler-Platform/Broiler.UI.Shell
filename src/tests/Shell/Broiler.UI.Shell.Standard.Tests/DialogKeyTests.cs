namespace Broiler.UI.Standard.Tests;

/// <summary>
/// Enter accepts a dialog and Escape cancels it whichever host sends the key. Hosts name and number keys differently,
/// and on Linux and Android a letter or a sign can have the code that Enter or Escape has on Windows.
/// </summary>
public sealed class DialogKeyTests
{
    public static TheoryData<string> Names => ["About", "Color", "File", "Font", "Print", "Scan"];

    [Theory]
    [MemberData(nameof(Names))]
    public void Enter_And_Escape_Close_A_Dialog_Whichever_Host_Sends_Them(string name)
    {
        // The Win32 adapter, the Windows package, Broiler.Code on Linux and Android; and the number pad's Enter on Linux.
        foreach ((string key, int code) in new[] { ("VirtualKey:13", 13), ("Enter", 13), ("Enter", 28), ("Enter", 66), ("NumpadEnter", 96) })
            Assert.Equal($"{key} {code}: taken, Accepted", $"{key} {code}: {Press(name, key, code)}");

        foreach ((string key, int code) in new[] { ("VirtualKey:27", 27), ("Escape", 27), ("Escape", 1), ("Escape", 111) })
            Assert.Equal($"{key} {code}: taken, Cancelled", $"{key} {code}: {Press(name, key, code)}");
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void Typing_Does_Not_Close_A_Dialog(string name)
    {
        // "=", "]" and "7" on Linux, "6" and "1" on Android. Windows has Enter, Escape and Backspace under these codes.
        foreach ((string key, int code) in new[] { ("Equal", 13), ("BracketRight", 27), ("7", 8), ("Digit6", 13), ("Digit1", 8) })
            Assert.Equal($"{key} {code}: left, open", $"{key} {code}: {Press(name, key, code)}");
    }

    /// <summary>Shows a dialog and presses a key. Tells whether something took the key, and what became of the dialog.</summary>
    private static string Press(string name, string key, int code)
    {
        using DialogScene scene = DialogScene.Show(name);
        bool isTaken = scene.Press(key, code);
        return $"{(isTaken ? "taken" : "left")}, {(scene.Dialog.IsClosed ? scene.Dialog.CompletedResult.Kind : "open")}";
    }
}

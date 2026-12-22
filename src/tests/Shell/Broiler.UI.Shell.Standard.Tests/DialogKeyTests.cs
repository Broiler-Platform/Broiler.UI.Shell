using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Broiler.Graphics.Geometry;
using Broiler.Graphics.Imaging;
using Broiler.Graphics.Paging;
using Broiler.Graphics.RenderList;
using Broiler.Input;
using Broiler.Input.Keyboard;
using Broiler.UI.AboutDialog.Standard;
using Broiler.UI.ColorDialog.Standard;
using Broiler.UI.Dialog;
using Broiler.UI.FileDialog;
using Broiler.UI.FileDialog.Standard;
using Broiler.UI.FontDialog.Standard;
using Broiler.UI.PrintDialog;
using Broiler.UI.PrintDialog.Standard;
using Broiler.UI.ScanDialog;
using Broiler.UI.ScanDialog.Standard;
using Broiler.UI.Window.Standard;

namespace Broiler.UI.Standard.Tests;

/// <summary>
/// Enter accepts a dialog and Escape cancels it whichever host sends the key. Hosts name and number keys differently,
/// and on Linux and Android a letter or a sign can have the code that Enter or Escape has on Windows.
/// </summary>
public sealed class DialogKeyTests
{
    private static readonly Dictionary<string, Func<UiDialog>> Dialogs = new()
    {
        ["About"] = () => new StandardAboutDialog(),
        ["Color"] = () => new StandardColorDialog(),
        ["File"] = () => new StandardFileDialog(new EmptyFolders()) { Mode = UiFileDialogMode.Save, CurrentDirectory = "/data/one", FileName = "name" },
        ["Font"] = () => new StandardFontDialog(),
        ["Print"] = () => new StandardPrintDialog { PrintHost = new Printer(), Document = new OnePage() },
        ["Scan"] = () => new StandardScanDialog { ScanHost = new Scanner() },
    };

    public static TheoryData<string> Names => [.. Dialogs.Keys];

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

    /// <summary>Shows a dialog over a window and presses a key. Tells whether something took the key, and what became of the dialog.</summary>
    private static string Press(string name, string key, int code)
    {
        using UiSession session = new StandardUiSessionBuilder().WithDispatcher(new ImmediateUiDispatcher()).Build(new Host());
        var owner = new StandardWindow();
        session.AddRoot(owner);
        UiDialog dialog = Dialogs[name]();
        _ = dialog.ShowModal(owner);
        session.RenderFrame();

        bool isTaken = session.DispatchInput(UiInputEvent.FromKeyboardKey(new KeyboardKeyEvent(
            new InputEventHeader(InputDeviceId.FromOpaqueValue("keyboard"), new InputTimestamp(1, TimeSpan.TicksPerSecond, "keys"), 1),
            KeyboardKey.FromName(key), KeyboardKeyTransition.Down, KeyboardModifierState.None, code, 0, 1, false, false, Source: InputEventSource.Synthetic)));
        return $"{(isTaken ? "taken" : "left")}, {(dialog.IsClosed ? dialog.CompletedResult.Kind : "open")}";
    }

    private sealed class EmptyFolders : IUiFileDialogDirectoryProvider
    {
        public Task<IReadOnlyList<UiFileDialogEntry>> GetEntriesAsync(string directory, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<UiFileDialogEntry>>([]);
    }

    private sealed class Printer : IUiPrintHost
    {
        public bool ShowsSystemPrintDialog => false;
        public IReadOnlyList<UiPrinterInfo> GetPrinters() => [new UiPrinterInfo("Office", IsDefault: true)];
        public UiPrinterCapabilities GetCapabilities(string printerName) => new();

        public Task<UiPrintResult> PrintAsync(UiPrintJob job, CancellationToken cancellationToken = default) =>
            Task.FromResult(UiPrintResult.Printed(1));
    }

    private sealed class OnePage : IBPagedDocument
    {
        public string Title => "Page";
        public BPageSetup PreferredSetup => BPageSetup.Default;

        public IBPageSource Paginate(BPageSetup setup, CancellationToken cancellationToken = default) =>
            new BPageCollection([new BPageBuilder(setup.PageSize).Build()]);
    }

    private sealed class Scanner : IUiScanHost
    {
        public bool ShowsSystemScanDialog => false;
        public IReadOnlyList<UiScannerInfo> GetScanners() => [new UiScannerInfo("Office", IsDefault: true)];
        public UiScannerCapabilities GetCapabilities(string scannerName) => new();

        public Task<UiScanResult> ScanAsync(UiScanJob job, CancellationToken cancellationToken = default) =>
            Task.FromResult(UiScanResult.Scanned([new BPixelBuffer(1, 1, new byte[4])], job.Settings.Dpi, job.Settings.PageSetup.PageSize));
    }

    private sealed class Host : IUiHost
    {
        public BSize ViewportSize => new(900, 700);
        public double Scale => 1;
        public BRenderList CreateRenderList(int capacity = 0) => new(capacity);
        public void Invalidate(UiInvalidation invalidation) { }
        public void Present(BRenderList renderList) { }
    }
}

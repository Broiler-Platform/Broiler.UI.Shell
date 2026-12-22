using Broiler.Graphics.Geometry;
using Broiler.Graphics.Imaging;
using Broiler.Graphics.Paging;
using Broiler.Graphics.RenderList;
using Broiler.Input;
using Broiler.Input.Keyboard;
using Broiler.Input.Mouse;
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
/// One dialog in one state, shown over a window. Between them the scenes draw everything that a property of a dialog
/// changes.
/// </summary>
internal sealed class DialogScene : IUiHost, IDisposable
{
    private static readonly Dictionary<string, (Func<UiDialog> Create, Action<DialogScene>? Enter)> Scenes = new()
    {
        ["About"] = (() => new StandardAboutDialog { ProductName = "Product", ProductUrl = new Uri("https://example.org/") }, null),
        ["About with the pointer on its close button"] = (() => new StandardAboutDialog(), PointAtCloseButton),
        ["Color"] = (() => new StandardColorDialog(), null),
        ["Color with the pointer on its close button"] = (() => new StandardColorDialog(), PointAtCloseButton),
        ["File"] = (() => new StandardFileDialog(new EmptyFolders()) { Mode = UiFileDialogMode.Save, CurrentDirectory = "/data/one", FileName = "name" }, null),
        ["Font"] = (() => new StandardFontDialog { Underline = true, Strikethrough = true }, null),
        ["Print"] = (() => new StandardPrintDialog { PrintHost = new Printer(), Document = new OnePage() }, null),
        ["Print without a printer"] = (() => new StandardPrintDialog(), null),
        ["Scan"] = (() => new StandardScanDialog { ScanHost = new Scanner() }, null),
        ["Scan without a scanner"] = (() => new StandardScanDialog(), null),
    };

    private readonly UiSession _session;
    private readonly StandardWindow _owner = new();
    private UiInvalidationKind _asked;
    private BRenderCommand[] _frame = [];

    private DialogScene(UiDialog dialog, StandardThemeTokens? theme)
    {
        Dialog = dialog;
        _session = new StandardUiSessionBuilder().WithDispatcher(new ImmediateUiDispatcher()).Build(this);
        _session.AddRoot(_owner);
        _ = dialog.ShowModal(_owner);
        if (theme is not null)
            StandardThemeController.Apply(_session, theme);
        FrameFromScratch();
    }

    public static TheoryData<string> Names => [.. Scenes.Keys];

    public UiDialog Dialog { get; }

    public BSize ViewportSize => new(900, 700);

    public double Scale => 1;

    public static DialogScene Show(string name, StandardThemeTokens? theme = null)
    {
        (Func<UiDialog> create, Action<DialogScene>? enter) = Scenes[name];
        var scene = new DialogScene(create(), theme);
        enter?.Invoke(scene);
        scene.FrameFromScratch();
        return scene;
    }

    /// <summary>The frame a host shows next: the same one again, unless something asked for a repaint.</summary>
    public BRenderCommand[] NextFrame()
    {
        for (int frame = 0; _asked != UiInvalidationKind.None; frame++)
        {
            Assert.True(frame < 10, "The dialog asks for one frame after the other.");
            _asked = UiInvalidationKind.None;
            _session.RenderFrame();
        }

        return _frame;
    }

    public BRenderCommand[] FrameFromScratch()
    {
        InvalidateAll(_owner);
        return NextFrame();
    }

    /// <summary>Presses a key as a host reports it, by name and code. Returns whether something took it.</summary>
    public bool Press(string key, int code) =>
        _session.DispatchInput(UiInputEvent.FromKeyboardKey(new KeyboardKeyEvent(
            Header("keyboard"), KeyboardKey.FromName(key), KeyboardKeyTransition.Down, KeyboardModifierState.None,
            code, 0, 1, false, false, Source: InputEventSource.Synthetic)));

    public BRenderList CreateRenderList(int capacity = 0) => new(capacity);

    // Hosts tell screen readers about a semantic change; it does not make them paint.
    public void Invalidate(UiInvalidation invalidation) => _asked |= invalidation.Kind & ~UiInvalidationKind.Semantic;

    public void Present(BRenderList renderList) => _frame = [.. renderList.Commands];

    public void Dispose() => _session.Dispose();

    private static void PointAtCloseButton(DialogScene scene)
    {
        BRect bounds = scene.Dialog.Bounds;
        scene._session.DispatchInput(UiInputEvent.FromMouseMove(new MouseMoveEvent(
            Header("mouse"), InputPoint.ClientDeviceIndependentPixels(bounds.Right - 10, bounds.Top + 10), MouseButtons.None, InputEventSource.Synthetic)));
    }

    private static void InvalidateAll(UiElement element)
    {
        element.InvalidateMeasure();
        element.InvalidateRender();
        foreach (UiElement child in element.Children)
            InvalidateAll(child);
    }

    private static InputEventHeader Header(string id) =>
        new(InputDeviceId.FromOpaqueValue(id), new InputTimestamp(1, TimeSpan.TicksPerSecond, "dialogs"), 1);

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
}

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Novara.Models;
using Novara.Services;
using WinRT.Interop;

namespace Novara.Pages;

public sealed partial class FilePathPage : Page
{
    private readonly HashSet<Border> _starredCards = new();
    private Border? _pinnedCard;
    private readonly Dictionary<Border, Viewbox> _pinIcons = new();
    private readonly Dictionary<Border, Viewbox> _starIcons = new();
    private readonly Dictionary<Border, Windows.UI.Color> _cardBaseBorderColor = new();
    private Border? _pendingDeleteCard;
    private Border? _editingPathCard;
    private Border? _configCard;
    private bool _configArgsHadText;


    private string _configOrigArgs = "";
    private string _configOrigWorkingDir = "";
    private bool _configOrigUseArgs;
    private bool _configOrigAdmin;
    private bool _configDirPickerOpen;

    private string _editPathOrigName = "";
    private string _editPathOrigPath = "";
    private string _editPathOrigNote = "";
    private readonly Dictionary<Border, (string name, string path, string note)> _pathCardData = new();
    private readonly Dictionary<Border, FilePathEntry> _pathEntries = new();
    private readonly Dictionary<Border, Button> _launchButtons = new();
    private readonly Dictionary<Border, (Microsoft.UI.Xaml.Shapes.Path circle, Microsoft.UI.Xaml.Shapes.Path triangle)> _launchIconShapes = new();
    private readonly Dictionary<Border, Border> _cardDividers = new();
    private bool _suppressCardTap;

    private readonly Dictionary<Border, DateTime> _createdAt = new();

    private readonly Dictionary<Border, Guid> _cardIds = new();
    private bool _storeLoaded;
    private Novara.Models.NovaraDatabase? _loadedDb;
    private bool _confirming;
    private int _newPathGen;

    private readonly Dictionary<Grid, int> _dialogGens = new();
    private readonly Dictionary<Grid, Border> _dialogMap = new();
    private readonly DialogUi.DialogWidthFit _dialogWidthFit = new();
    private readonly DialogUi.DialogScrollFit _dialogScrollFit = new();
    private bool _entrancePlayed;
    private bool _renderInProgress;
    private System.Threading.CancellationTokenSource? _renderCts;
    private bool _persistAfterRender;
    private DispatcherTimer? _autoCheckTimer;
    private readonly Dictionary<TextBox, System.Threading.CancellationTokenSource> _flashCtsMap = new();
    private readonly Dictionary<TextBox, Microsoft.UI.Xaml.Media.Brush> _flashOriginalBgs = new();
    private readonly Dictionary<Border, Button> _openButtons = new();
    private readonly HashSet<Border> _invalidOpenCards = new();
    private readonly Dictionary<Border, Button> _copyButtons = new();
    private readonly Dictionary<Border, Button> _openFileButtons = new();
    private readonly HashSet<Border> _cardIsFile = new();
    private readonly HashSet<Border> _cardIsFolder = new();
    private readonly Dictionary<Border, TextBlock> _propertyTexts = new();
    private readonly Dictionary<Border, Storyboard> _propertyBreaths = new();


    private Border? _dragCard;
    private bool _dragging;
    private Point _grabOffset;
        private Image? _dragGhost;
        private Border? _dropIndicator;
        private Border? _dropIndicatorBar;
        private int _dropIndex;
        private int _dragOriginIndex;
        private List<(FrameworkElement fe, double top, double half)>? _dropCache;
        private bool _dropCacheDirty;
    private Point _lastPointerInRoot;
    private int _autoScrollDir;
    private int _autoScrollFrame;
    private bool _autoScrollActive;


    internal async void ScrollToMain()
    {
        await Services.SmoothScroller.ScrollToTopAsync(PathScrollViewer);
    }

    public FilePathPage()
    {
        InitializeComponent();
        App.ApplyAutomationNames(this);
        Novara.Services.DialogDepth.AttachContainer((Grid)Content);
        PickPathIcon.Data = App.CreateGeometry(IconData.PickFolder);
        ConfigBrowseIcon.Data = App.CreateGeometry(IconData.PickFolder);
        ConfigClearIcon.Data = App.CreateGeometry(IconData.Delete);


        ConfigWorkingDirBox.AddHandler(UIElement.PointerPressedEvent,
            new PointerEventHandler(ConfigWorkingDir_PointerPressed), true);
        PickPathButton.Flyout = BuildPickPathMenu();
        PickPathButton.PointerEntered += (_, _) => PickPathIcon.Opacity = 1.0;
        PickPathButton.PointerExited += (_, _) => PickPathIcon.Opacity = 0.6;
        KeyDown += Page_KeyDown;
        PathPropertyService.Updated += OnPathPropertyUpdated;
        PathPropertyService.FeatureToggled += OnPathPropertyFeatureToggled;

        DeleteConfirmOverlay.ContextRequested += (_, e) => e.Handled = true;
        ConfigOverlay.ContextRequested += (_, e) => e.Handled = true;


        NewPathOverlay.ContextRequested += (_, e) => e.Handled = true;
        ContentRoot.SizeChanged += (_, _) => ReclampVisibleDialogs();
        Loaded += (_, _) => {



        PathPropertyService.Updated -= OnPathPropertyUpdated;
        PathPropertyService.Updated += OnPathPropertyUpdated;
        PathPropertyService.FeatureToggled -= OnPathPropertyFeatureToggled;
        PathPropertyService.FeatureToggled += OnPathPropertyFeatureToggled;
        LoadFromStore();
        _ = CheckAllPaths(); SyncPathPropertyTargets(); PathPropertyService.RefreshAll();
        if (_autoCheckTimer == null) { _autoCheckTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(30) }; _autoCheckTimer.Tick += (_, _) => _ = CheckAllPaths(); _autoCheckTimer.Start(); } };
        Unloaded += (_, _) => { PathPropertyService.Updated -= OnPathPropertyUpdated; PathPropertyService.FeatureToggled -= OnPathPropertyFeatureToggled; StopAllPropertyBreaths();
            HidePathDropVeil();
            _pathCheckCts?.Cancel();
            _npProbePendingPath = null; _npProbeGen++;





            _renderCts?.Cancel();
            _autoCheckTimer?.Stop(); _autoCheckTimer = null; NewPathOverlay.Visibility = Visibility.Collapsed; ConfigOverlay.Visibility = Visibility.Collapsed; DeleteConfirmOverlay.Visibility = Visibility.Collapsed; _pendingDeleteCard = null; _editingPathCard = null; _configCard = null; _deleteConfirming = false;
         foreach (var cts in _flashCtsMap.Values) { cts.Cancel(); cts.Dispose(); } _flashCtsMap.Clear();

            if (_dragCard != null && _cardBaseBorderColor.TryGetValue(_dragCard, out var baseColor)) { _dragCard.BorderBrush = new SolidColorBrush(baseColor); _dragCard.BorderThickness = new Thickness(1); _dragCard.Opacity = 1; _dragCard.RenderTransform = new TranslateTransform(); }
            _dragging = false; _dragCard = null; _suppressCardTap = false; if (_dragGhost != null) { DragLayer.Children.Remove(_dragGhost); _dragGhost = null; } if (_dropIndicator != null) { PathList.Children.Remove(_dropIndicator); _dropIndicator = null; } _dropCache = null; StopAutoScroll(); DialogDepth.VeilClear();
            _dialogGens.Clear(); _dialogMap.Clear(); _dialogWidthFit.Clear(); _dialogScrollFit.Clear();
        };
    }


    public void StealFocus() => FocusSink.Focus(FocusState.Programmatic);

    private async void LoadFromStore()
    {


        if (_storeLoaded) return;
        _loadedDb = App.Store?.Database;
        EmptyHint.Visibility = Visibility.Collapsed;
        var db = App.Store?.Database;

        if (db == null) { UpdateEmptyHint(); return; }

        var entries = db.PathBackupItems.Where(x => !x.IsDeleted).ToList();




        var pinnedRows = entries.Where(x => x.IsPinned).ToList();
        if (pinnedRows.Count > 1)
        {
            for (int i = 1; i < pinnedRows.Count; i++) pinnedRows[i].IsPinned = false;
            _ = App.Store?.SaveAsync();
        }

        bool playEntrance = !_entrancePlayed;
        int entIdx = 0;


        _renderInProgress = true;



        ResetCardState();
        _renderCts?.Cancel();
        var renderCts = _renderCts = new System.Threading.CancellationTokenSource();
        try
        {
            await ChunkedRender.RunAsync(entries.Count, 8, DispatcherQueue, (s, e) =>
            {


                string wsNow = App.CurrentWorkspaceId;
                bool wsActiveNow = !string.IsNullOrEmpty(wsNow);
                for (int i = s; i < e; i++)
                {
                    var entry = entries[i];
                    var card = BuildPathCard(entry.Name, entry.Path, entry.Note, i);
                    if (wsActiveNow && !string.Equals(entry.WorkspaceId ?? "", wsNow, StringComparison.Ordinal)) card.Visibility = Visibility.Collapsed;
                    _pathEntries[card] = entry;
                    _cardIds[card] = entry.Id;
                    _createdAt[card] = entry.CreatedAt;
                    if (entry.IsStarred) { _starredCards.Add(card); if (_starIcons.TryGetValue(card, out var si)) si.Visibility = Visibility.Visible; }
                    if (entry.IsPinned && _pinnedCard == null) { _pinnedCard = card; if (_pinIcons.TryGetValue(card, out var pi)) pi.Visibility = Visibility.Visible; }
                    PathList.Children.Add(card);
                    if (playEntrance && entIdx < 10) App.PlayCardEntrance(card, entIdx); entIdx++;
                }
            }, renderCts.Token);
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex)
        {




            System.Diagnostics.Debug.WriteLine($"路径页列表渲染失败（页面将被重建）: {ex}");
            App.MainWindow?.RetireTabPage(typeof(FilePathPage));
            return;
        }





        finally
        {
            renderCts.Dispose();
            if (ReferenceEquals(_renderCts, renderCts)) { _renderCts = null; _renderInProgress = false; }
        }

        _storeLoaded = true;
        _entrancePlayed = true;
        try
        {
            ReorderCards();
            ApplyCardFilters();
            _ = CheckAllPaths();
            SyncPathPropertyTargets();
            if (_persistAfterRender) { _persistAfterRender = false; PersistOrderAndSave(); }
        }
        catch (Exception ex)
        {

            System.Diagnostics.Debug.WriteLine($"路径页收尾失败（页面保持已加载）: {ex}");
            Novara.Services.CrashLogger.LogNote("FilePathPagePostRender", ex.Message);
        }
    }





    private void ResetCardState()
    {
        PathList.Children.Clear();
        _cardIds.Clear();
        _createdAt.Clear();
        _pathCardData.Clear();
        _pathEntries.Clear();
        _launchButtons.Clear();
        _launchIconShapes.Clear();
        _cardDividers.Clear();
        _cardBaseBorderColor.Clear();
        _starIcons.Clear();
        _pinIcons.Clear();
        _openButtons.Clear();
        _copyButtons.Clear();
        _pathStatusGens.Clear();
        _starredCards.Clear();
        _invalidOpenCards.Clear();
        StopAllPropertyBreaths();
        _propertyTexts.Clear();
        _openFileButtons.Clear();
        _cardIsFile.Clear();
        _cardIsFolder.Clear();
        _pinnedCard = null;
    }

    private void PersistOrderAndSave()
    {
        if (_renderInProgress) { _persistAfterRender = true; return; }
        if (_loadedDb != null && !ReferenceEquals(_loadedDb, App.Store?.Database)) return;
        var db = App.Store?.Database;
        if (db == null) return;
        var softDeleted = db.PathBackupItems.Where(x => x.IsDeleted).ToList();
        var byId = db.PathBackupItems.ToDictionary(x => x.Id);
        var ordered = new List<FilePathEntry>();
        foreach (var child in PathList.Children)
            if (child is Border b && _cardIds.TryGetValue(b, out var id) && byId.TryGetValue(id, out var e))
                ordered.Add(e);


        var pathKnownIds = ordered.Select(x => x.Id).Concat(softDeleted.Select(x => x.Id)).ToHashSet();
        var pathOrphans = byId.Values.Where(x => !x.IsDeleted && !pathKnownIds.Contains(x.Id)).ToList();


        var pathSeen = ordered.Select(x => x.Id).ToHashSet();
        db.PathBackupItems.Clear();
        db.PathBackupItems.AddRange(ordered);
        db.PathBackupItems.AddRange(softDeleted.Where(x => !pathSeen.Contains(x.Id)));
        db.PathBackupItems.AddRange(pathOrphans);
        App.Store?.SaveAsync();
    }

    private void SyncPinEntity()
    {
        var db = App.Store?.Database;
        if (db == null) return;
        Guid? pinnedId = _pinnedCard != null && _cardIds.TryGetValue(_pinnedCard, out var pid) ? pid : null;
        foreach (var e in db.PathBackupItems) e.IsPinned = e.Id == pinnedId;
    }

    private void SyncStarEntity(Border card)
    {
        if (!_cardIds.TryGetValue(card, out var id)) return;
        var e = App.Store?.Database.PathBackupItems.FirstOrDefault(x => x.Id == id);
        if (e != null) e.IsStarred = _starredCards.Contains(card);
    }

    private void UpdateEmptyHint()
    {
        bool anyVisible = false;
        foreach (var c in PathList.Children) if (c.Visibility == Visibility.Visible) { anyVisible = true; break; }
        if (anyVisible) { EmptyHint.Visibility = Visibility.Collapsed; return; }

        var title = !string.IsNullOrEmpty(App.CurrentWorkspaceId) ? App.GetString("Workspace_EmptyHint") : App.GetString("Path_Empty_Tip");
        EmptyHint.Content = Novara.Services.EmptyHintBuilder.Build(
            Novara.Services.SealEmptyArt.HandPath, Novara.Services.SealEmptyArt.ArrowPath,
            Novara.Services.SealEmptyArt.CanvasWidth, Novara.Services.SealEmptyArt.CanvasHeight,
            title, App.GetString("Path_Empty_Sub"));
        EmptyHint.Visibility = Visibility.Visible;
    }


    public void ApplyCardFilters()
    {
        string wsId = App.CurrentWorkspaceId;
        bool wsActive = !string.IsNullOrEmpty(wsId);
        bool visibilityChanged = false;
        var becameVisible = new List<Border>();
        var db = App.Store?.Database;


        Dictionary<Guid, string>? wsById = null;
        if (wsActive && db != null)
        {
            wsById = new Dictionary<Guid, string>();
            foreach (var p in db.PathBackupItems) wsById[p.Id] = p.WorkspaceId ?? "";
        }
        foreach (var child in PathList.Children)
        {
            if (child is not Border b) continue;
            bool wsMatch = true;

            if (wsById != null && _cardIds.TryGetValue(b, out var id))
                wsMatch = wsById.TryGetValue(id, out var cw) && cw == wsId;
            var wanted = wsMatch ? Visibility.Visible : Visibility.Collapsed;
            if (b.Visibility != wanted)
            {
                if (wanted == Visibility.Visible) becameVisible.Add(b);
                b.Visibility = wanted;
                visibilityChanged = true;
            }
        }



        if (visibilityChanged)
        {
            if (becameVisible.Count > 0) _ = CheckPaths(becameVisible);
            SyncPathPropertyTargets();
        }
        UpdateEmptyHint();
    }






    public bool FlashPathById(Guid id)
    {
        foreach (var (card, cid) in _cardIds)
        {
            if (cid != id) continue;
            try
            {
                var t = card.TransformToVisual(PathScrollViewer);
                var pt = t.TransformPoint(new Windows.Foundation.Point(0, 0));
                PathScrollViewer.ChangeView(null, System.Math.Max(0, PathScrollViewer.VerticalOffset + pt.Y - 20), null, false);
            }
            catch { }
            App.FlashCard(card);
            return true;
        }
        return false;
    }


    public void OpenNewPathDialogWith(string path)
    {


        if (IsAnyDialogOpen()) return;
        ShowNewPathDialog();
        NewPathInputBox.Text = path;
    }




    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _pathDropWatchdog;
    private readonly HashSet<string> _dragHintsShown = new();
    private bool _dragRejectEvaluated;

    private void ShowPathDropVeil()
    {
        App.MainWindow?.ShowSealDropVeil();
        if (_pathDropWatchdog is null)
        {
            _pathDropWatchdog = DispatcherQueue.CreateTimer();
            _pathDropWatchdog.Interval = TimeSpan.FromMilliseconds(300);
            _pathDropWatchdog.IsRepeating = false;
            _pathDropWatchdog.Tick += (_, _) => App.MainWindow?.HideSealDropVeil();
        }
        _pathDropWatchdog.Stop();
        _pathDropWatchdog.Start();
    }

    private void HidePathDropVeil()
    {
        App.MainWindow?.HideSealDropVeil();
        _pathDropWatchdog?.Stop();
    }





    private bool IsAnyDialogOpen()
        => NewPathOverlay.Visibility == Visibility.Visible
           || ConfigOverlay.Visibility == Visibility.Visible
           || DeleteConfirmOverlay.Visibility == Visibility.Visible;

    private void ContentRoot_DragOver(object sender, DragEventArgs e)
    {
        var hasItems = e.DataView.Contains(StandardDataFormats.StorageItems);
        var dialogOpen = IsAnyDialogOpen();
        var accept = hasItems && !dialogOpen;
        e.AcceptedOperation = accept ? DataPackageOperation.Copy : DataPackageOperation.None;
        e.Handled = true;
        if (accept) { ShowPathDropVeil(); return; }
        HidePathDropVeil();






        if (dialogOpen) return;
        if (_dragRejectEvaluated) return;
        _dragRejectEvaluated = true;

        var hasAnyFormats = false;
        var formats = "";
        var integrity = ProcessIntegrity.Level;
        try
        {
            var list = e.DataView.AvailableFormats;
            hasAnyFormats = list is { Count: > 0 };
            formats = list == null ? "" : string.Join(",", list);
        }
        catch {  }
        var reason = FilePathDragDiagnostics.Classify(dialogOpen, hasItems, hasAnyFormats, integrity);
        if (reason is null or FilePathDragDiagnostics.DialogOpen) return;
        if (!_dragHintsShown.Add(reason)) return;
        CrashLogger.LogNote("PathDrag",
            $"{reason}; integrity={integrity}; session={System.Diagnostics.Process.GetCurrentProcess().SessionId}; formats={formats}");
        App.ShowToast(App.GetString(reason == FilePathDragDiagnostics.Elevated
            ? "Path_Drag_ElevatedHint"
            : "Path_Drag_ShellHint"));
    }

    private void ContentRoot_DragLeave(object sender, DragEventArgs e)
    {
        HidePathDropVeil();
        _dragRejectEvaluated = false;
    }

    private async void ContentRoot_Drop(object sender, DragEventArgs e)
    {
        HidePathDropVeil();
        _dragRejectEvaluated = false;
        e.Handled = true;
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        if (IsAnyDialogOpen()) return;

        var deferral = e.GetDeferral();
        try
        {
            var items = await e.DataView.GetStorageItemsAsync();


            var usable = items.Where(i => !string.IsNullOrEmpty(i.Path)).ToList();
            if (usable.Count == 0)
            {
                App.ShowToast(App.GetString("Path_Drop_NoPath"), ToastTone.Error);
                return;
            }
            OpenNewPathDialogWith(usable[0].Path);

            if (usable.Count > 1) App.ShowToast(App.GetString("Path_Drop_FirstOnly"));
        }
        finally
        {
            deferral.Complete();
        }
    }

    private void ShowConfigDialog(Border card)
    {
        if (!_pathEntries.TryGetValue(card, out var entry)) return;
        _configCard = card;

        var lines = new List<string>();
        var type = _cardIsFile.Contains(card)
            ? App.GetString("Path_Config_TypeFile")
            : (_cardIsFolder.Contains(card)
                ? App.GetString("Path_Config_TypeFolder")
                : App.GetString("Path_Config_TypeUnknown"));
        lines.Add($"{App.GetString("Path_Config_Type")}: {type}");
        lines.Add($"{App.GetString("Path_Config_FullPath")}: {entry.Path}");

        if (PathPropertyService.TryGet(entry.Path, out var result, out var scanning, out _, out _, out _))
        {
            if (scanning)
            {
                lines.Add($"{App.GetString("Path_Prop_Size")}: {App.GetString("Path_Prop_Scanning")}");
            }
            else if (result is { State: PathPropertyState.Ready } r)
            {
                lines.Add($"{App.GetString("Path_Prop_Size")}: {PathPropertyFormatter.FormatSize(r.Bytes ?? 0)} · " +
                          $"{App.GetString("Path_Prop_Files")} {PathPropertyFormatter.FormatCount(r.Files ?? 0)} · " +
                          $"{App.GetString("Path_Prop_Folders")} {PathPropertyFormatter.FormatCount(r.Folders ?? 0)}");
                if (r.CreatedAtUtc is { } created)
                    lines.Add($"{App.GetString("Path_Prop_Created")}: {created.ToLocalTime():g}");
                if (r.ModifiedAtUtc is { } modified)
                    lines.Add($"{App.GetString("Path_Prop_Modified")}: {modified.ToLocalTime():g}");
            }
            else
            {
                lines.Add($"{App.GetString("Path_Prop_Size")}: - · {App.GetString("Path_Prop_Files")} - · {App.GetString("Path_Prop_Folders")} -");
            }
        }
        else
        {


            lines.Add($"{App.GetString("Path_Prop_Size")}: " + (PathPropertyService.IsFeatureEnabled()
                ? App.GetString("Path_Prop_Scanning")
                : "-"));
        }

        var probe = _invalidOpenCards.Contains(card)
            ? App.GetString("Path_Prop_Invalid")
            : (PathPropertyService.TryGet(entry.Path, out var probeResult, out var probeScanning, out _, out _, out _) && !probeScanning
                && probeResult is { State: PathPropertyState.Ready }
                ? App.GetString("Path_Config_ProbeValid")
                : PathPropertyService.IsFeatureEnabled()
                    ? App.GetString("Path_Prop_Scanning")
                    : "-");
        lines.Add($"{App.GetString("Path_Config_Probe")}: {probe}");
        ConfigPropertiesText.Text = string.Join("\n", lines);

        ConfigArgsBox.Text = entry.LaunchArguments;
        ConfigArgsCheck.IsChecked = !string.IsNullOrWhiteSpace(entry.LaunchArguments) && entry.AlwaysUseArguments;
        _configArgsHadText = !string.IsNullOrWhiteSpace(entry.LaunchArguments);
        ConfigWorkingDirBox.Text = entry.WorkingDirectory;
        ConfigAdminCheck.IsChecked = entry.AlwaysAdmin;

        _configOrigArgs = entry.LaunchArguments ?? "";
        _configOrigWorkingDir = (entry.WorkingDirectory ?? "").Trim();
        _configOrigUseArgs = !string.IsNullOrWhiteSpace(_configOrigArgs) && entry.AlwaysUseArguments;
        _configOrigAdmin = entry.AlwaysAdmin;
        UpdateConfigDirtyState();



        var isFolder = _cardIsFolder.Contains(card);
        ConfigLaunchSection.Visibility = !isFolder && FilePathRunnable.IsRunnable(entry.Path, isFolder)
            ? Visibility.Visible
            : Visibility.Collapsed;
        UpdateConfigArgsState();

        DialogUi.ShowOverlay(ContentRoot, _dialogGens, _dialogMap, ConfigOverlay, ConfigDialog, ConfigDialogTransform, _dialogWidthFit);
        DialogDepth.VeilShow();
    }

    private void HideConfigDialog()
    {
        _configCard = null;
        DialogDepth.VeilHide();
        DialogUi.HideOverlay(ContentRoot, _dialogGens, _dialogMap, ConfigOverlay, ConfigDialog, ConfigDialogTransform, () => { });
    }

    private void ConfigClose_Click(object sender, RoutedEventArgs e) => HideConfigDialog();
    private void ConfigCancel_Click(object sender, RoutedEventArgs e) => HideConfigDialog();
    private void ConfigScrim_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, ConfigScrim)) HideConfigDialog();
    }

    private void ConfigField_Changed(object sender, RoutedEventArgs e)
    {
        UpdateConfigArgsState();
        UpdateConfigDirtyState();
    }


    private void UpdateConfigDirtyState()
    {
        if (_configCard == null) return;
        var args = ConfigArgsBox.Text ?? "";
        var workDir = (ConfigWorkingDirBox.Text ?? "").Trim();
        var useArgs = !string.IsNullOrWhiteSpace(args) && ConfigArgsCheck.IsChecked == true;
        var admin = ConfigAdminCheck.IsChecked == true;
        ConfigSaveButton.IsEnabled = args != _configOrigArgs
            || workDir != _configOrigWorkingDir
            || useArgs != _configOrigUseArgs
            || admin != _configOrigAdmin;
    }



    private void UpdateConfigArgsState()
    {
        var hasArguments = !string.IsNullOrWhiteSpace(ConfigArgsBox.Text);
        ConfigArgsCheck.IsEnabled = hasArguments;
        ConfigArgsCheck.Opacity = hasArguments ? 1.0 : 0.45;
        ConfigArgsCheck.Foreground = hasArguments
            ? App.GetBrush("AppTextPrimaryBrush")
            : App.GetBrush("AppTextTertiaryBrush");
        if (!hasArguments) ConfigArgsCheck.IsChecked = false;
        else if (!_configArgsHadText) ConfigArgsCheck.IsChecked = true;
        _configArgsHadText = hasArguments;
    }

    private void ConfigWorkingDir_PointerPressed(object sender, PointerRoutedEventArgs e)
    {

        if (!e.GetCurrentPoint(ConfigWorkingDirBox).Properties.IsLeftButtonPressed) return;
        PickConfigWorkingDirectory();
    }

    private void ConfigBrowse_Click(object sender, RoutedEventArgs e) => PickConfigWorkingDirectory();

    private void PickConfigWorkingDirectory()
    {
        if (_configCard == null || _configDirPickerOpen) return;
        _configDirPickerOpen = true;
        try
        {
            var path = FilePicker.PickFolder(startAtDesktop: true);
            if (path != null)
            {
                ConfigWorkingDirBox.Text = path;
                UpdateConfigDirtyState();
            }
        }
        catch (Exception ex)
        {
            CrashLogger.LogNote("FilePathConfigPicker", ex.Message);
            App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
        }
        finally
        {
            _configDirPickerOpen = false;
        }
    }

    private void ConfigClear_Click(object sender, RoutedEventArgs e)
    {
        ConfigWorkingDirBox.Text = "";
        UpdateConfigDirtyState();
    }

    private void ConfigSave_Click(object sender, RoutedEventArgs e)
    {
        if (_configCard == null || !_pathEntries.TryGetValue(_configCard, out var entry)) return;
        var hasArguments = !string.IsNullOrWhiteSpace(ConfigArgsBox.Text);
        entry.LaunchArguments = ConfigArgsBox.Text;
        entry.AlwaysUseArguments = hasArguments && ConfigArgsCheck.IsChecked == true;
        entry.WorkingDirectory = ConfigWorkingDirBox.Text.Trim();
        entry.AlwaysAdmin = ConfigAdminCheck.IsChecked == true;
        App.Store?.SaveAsync();


        if (FilePathLauncher.IsShortcut(entry.Path) && !string.IsNullOrWhiteSpace(entry.WorkingDirectory))
            App.ShowToast(App.GetString("Path_Config_ShortcutNoWorkingDir"));
        else
            App.ShowToast(App.GetString("Common_Toast_Modified"));
        HideConfigDialog();
    }

    private void ShowNewPathDialog(bool isEdit = false)
    {        _confirming = false; _newPathGen++;
        if (!isEdit)
        {
            _editingPathCard = null;
            NewPathNameBox.Text = "";
            NewPathInputBox.Text = "";
            NewPathNoteBox.Text = "";
            NewPathDialogTitle.Text = App.GetString("Path_New_Title");
        }

        DialogUi.ShowOverlay(ContentRoot, _dialogGens, _dialogMap, NewPathOverlay, NewPathDialog, NewPathDialogTransform, _dialogWidthFit);
        DialogDepth.VeilShow();
        UpdateNewPathConfirmState();
    }

    private void HideNewPathDialog()
    {
        _newPathGen++;
        _npProbeGen++;
        _npProbePendingPath = null;
        _editingPathCard = null;
        DialogDepth.VeilHide();
        DialogUi.HideOverlay(ContentRoot, _dialogGens, _dialogMap, NewPathOverlay, NewPathDialog, NewPathDialogTransform, () => { });
    }

    private void CloseNewPathDialog_Click(object sender, RoutedEventArgs e) => HideNewPathDialog();
    private void NewPathScrim_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, NewPathScrim)) HideNewPathDialog();
    }


    private MenuFlyout BuildPickPathMenu()
    {
        var cv = Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue;
        var menu = new MenuFlyout();
        menu.MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"];
        var fileItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Path_SelectFile"),
            Icon = new PathIcon
            {
                Data = (Geometry)cv(typeof(Geometry), IconData.PickFile),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };
        fileItem.Click += PickFileButton_Click;
        var folderItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Path_SelectFolder"),
            Icon = new PathIcon
            {
                Data = (Geometry)cv(typeof(Geometry), IconData.PickFolder),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };
        folderItem.Click += PickFolderButton_Click;
        menu.Items.Add(fileItem);
        menu.Items.Add(folderItem);
        return menu;
    }

    private void PickFileButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = FilePicker.PickFile("*.*");
            if (path != null) NewPathInputBox.Text = path;
        }
        catch (Exception ex)
        {
            CrashLogger.LogNote("FilePathPicker", ex.Message);
            App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
        }
    }

    private void PickFolderButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = FilePicker.PickFolder(startAtDesktop: true);
            if (path != null) NewPathInputBox.Text = path;
        }
        catch (Exception ex)
        {
            CrashLogger.LogNote("FilePathPicker", ex.Message);
            App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
        }
    }



    private bool _npProbeInFlight;
    private string? _npProbePendingPath;
    private int _npProbeGen;

    private async void UpdateNewPathConfirmState()
    {
        string name = NewPathNameBox.Text.Trim();
        string path = NewPathInputBox.Text.Trim().Trim('"');
        bool valid = !string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(path);




        if (_editingPathCard == null && valid)
        {
            _npProbePendingPath = path;
            if (_npProbeInFlight) return;
            _npProbeInFlight = true;
            var gen = _npProbeGen;
            try
            {
                while (_npProbePendingPath is { } probePath)
                {
                    _npProbePendingPath = null;
                    bool exists = false;
                    try
                    {
                        exists = await System.Threading.Tasks.Task.Run(() =>
                        {
                            try { return File.Exists(probePath) || Directory.Exists(probePath); }
                            catch { return false; }
                        });
                    }
                    catch { }
                    if (gen != _npProbeGen || !IsLoaded) return;

                    if (!string.Equals(NewPathInputBox.Text.Trim().Trim('"'), probePath, StringComparison.Ordinal))
                        continue;
                    bool enabled = exists && !string.IsNullOrWhiteSpace(NewPathNameBox.Text.Trim());
                    if (enabled && _editingPathCard != null && !PathContentChanged()) enabled = false;
                    NewPathConfirmButton.IsEnabled = enabled;
                }
            }
            finally
            {
                _npProbeInFlight = false;



                if (_npProbePendingPath is not null && IsLoaded
                    && !DispatcherQueue.TryEnqueue(UpdateNewPathConfirmState))
                    CrashLogger.LogNote("FilePathProbe", "pending probe not re-dispatched");
            }
            return;
        }


        _npProbePendingPath = null;

        if (valid && _editingPathCard != null && !PathContentChanged())
            valid = false;
        NewPathConfirmButton.IsEnabled = valid;
    }


    private bool PathContentChanged()
    {
        if (NewPathNameBox.Text.Trim() != _editPathOrigName) return true;
        if (NewPathInputBox.Text.Trim().Trim('"') != _editPathOrigPath) return true;
        if (NewPathNoteBox.Text.Trim() != _editPathOrigNote) return true;
        return false;
    }

    private void NewPathField_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateNewPathConfirmState();
    }

    private async void NewPathConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (_confirming) return; _confirming = true;
        var gen = _newPathGen;
        bool isEdit = _editingPathCard != null;
        var name = NewPathNameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            _confirming = false;
            FlashTextBox(NewPathNameBox);
            return;
        }

        var path = NewPathInputBox.Text.Trim().Trim('"');




        if (string.IsNullOrWhiteSpace(path))
        {
            _confirming = false;
            FlashTextBox(NewPathInputBox);
            return;
        }
        if (!isEdit)
        {
            bool exists;
            try
            {
                exists = await System.Threading.Tasks.Task.Run(() =>
                {
                    try { return Directory.Exists(path) || File.Exists(path); }
                    catch { return false; }
                });
            }
            catch { exists = false; }



            if (gen != _newPathGen || NewPathOverlay.Visibility != Visibility.Visible)
            {
                return;
            }
            if (!exists)
            {
                _confirming = false;
                FlashTextBox(NewPathInputBox);
                return;
            }
        }
        var note = NewPathNoteBox.Text.Trim();
        Border card;
        if (_editingPathCard != null)
        {
            var old = _editingPathCard;
            var oldCreated = _createdAt.TryGetValue(old, out var oc) ? oc : DateTime.Now;
            var idx = PathList.Children.IndexOf(old);
            card = BuildPathCard(name, path, note, idx >= 0 ? Math.Min(idx, 9) : 0);
            _createdAt[card] = oldCreated;
            if (idx >= 0)
                PathList.Children[idx] = card;
            else
                PathList.Children.Insert(0, card);
            App.PlayCardEntrance(card);

            bool wasStarred = _starredCards.Remove(old);
            if (wasStarred) { _starredCards.Add(card); if (_starIcons.TryGetValue(card, out var si)) si.Visibility = Visibility.Visible; }
            if (_pinnedCard == old) { _pinnedCard = card; if (_pinIcons.TryGetValue(card, out var np)) np.Visibility = Visibility.Visible; }

            if (_cardIds.TryGetValue(old, out var editId))
            {
                _cardIds[card] = editId;
                var editEntry = App.Store?.Database.PathBackupItems.FirstOrDefault(x => x.Id == editId);
                if (editEntry != null)
                {
                    editEntry.Name = name;
                    editEntry.Path = path;
                    editEntry.Note = note;
                    _pathEntries[card] = editEntry;
                }
            }
            _cardIds.Remove(old);
            _pinIcons.Remove(old);
            _starIcons.Remove(old);
            _pathCardData.Remove(old);
            _pathEntries.Remove(old);
            _launchButtons.Remove(old);
            _launchIconShapes.Remove(old);
            _cardDividers.Remove(old);
            _pathStatusGens.Remove(old);
            _cardBaseBorderColor.Remove(old);
            _openButtons.Remove(old);
            _copyButtons.Remove(old);
            _invalidOpenCards.Remove(old);
            _createdAt.Remove(old);
            if (_propertyBreaths.TryGetValue(old, out var oldBreath)) { oldBreath.Stop(); _propertyBreaths.Remove(old); }
            _propertyTexts.Remove(old);
            _openFileButtons.Remove(old);
            _cardIsFile.Remove(old);
            _cardIsFolder.Remove(old);
            _editingPathCard = null;
        }
        else
        {
            card = BuildPathCard(name, path, note, PathList.Children.Count);

            var entry = new FilePathEntry { Name = name, Path = path, Note = note, CreatedAt = DateTime.Now, WorkspaceId = App.CurrentWorkspaceId };
            App.Store?.Database.PathBackupItems.Add(entry);
            _pathEntries[card] = entry;
            _cardIds[card] = entry.Id;
            PathList.Children.Insert(0, card);
            App.PlayCardEntrance(card);
            ReorderCards();
        }
        ApplyCardFilters();
        SyncPathPropertyTargets();



        if (!string.IsNullOrWhiteSpace(path))
        {
            SetPathStatus(card, true);
            ProbePathStatusAsync(card, path);
        }
        PersistOrderAndSave();
        App.ShowToast(App.GetString(isEdit ? "Common_Toast_Modified" : "Common_Toast_Created"));
        HideNewPathDialog();
    }

    private Border BuildPathCard(string name, string path, string note, int index)
    {
        var cv = Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue;

        var card = new Border
        {
            CornerRadius = new CornerRadius(12),
            Background = App.GetBrush("AppSurfaceOverlayBrush"),
            BorderBrush = new SolidColorBrush(App.GetBrush("AppBorderBrush").Color),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(20, 8, 20, 8),
            HorizontalAlignment = HorizontalAlignment.Stretch,



            RenderTransform = new TranslateTransform { Y = 0 }
        };

        var mainGrid = new Grid();
        mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8, GridUnitType.Star) });
        mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });

        var leftGrid = new Grid();
        leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var titleRow = new Grid();
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleText = new TextBlock
        {
            Text = name,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 14,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            CharacterSpacing = App.GetCharacterSpacing(name, 180),
            Foreground = App.GetBrush("AppTextPrimaryBrush"),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetColumn(titleText, 0);
        titleRow.Children.Add(titleText);


        var iconStack = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 8,
            Margin = new Thickness(0, 0, 16, 0)
        };
        Grid.SetColumn(iconStack, 1);
        titleRow.Children.Add(iconStack);

        var pinIcon = new Viewbox
        {
            Width = 16, Height = 16,
            Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
            Child = new PathIcon
            {
                Data = (Geometry)cv(typeof(Geometry), IconData.CardPin),
                Foreground = new SolidColorBrush(PaperTheme.BrandColor)
            }
        };
        var starIcon = new Viewbox
        {
            Width = 16, Height = 16,
            Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
            Child = new PathIcon
            {
                Data = (Geometry)cv(typeof(Geometry), IconData.CardStar),
                Foreground = new SolidColorBrush(PaperTheme.BrandColor)
            }
        };
        pinIcon.Tapped += (_, e) => e.Handled = true;
        starIcon.Tapped += (_, e) => e.Handled = true;
        iconStack.Children.Add(starIcon);
        iconStack.Children.Add(pinIcon);
        _pinIcons[card] = pinIcon;
        _starIcons[card] = starIcon;

        Grid.SetRow(titleRow, 0);
        leftGrid.Children.Add(titleRow);

        var pathText = new TextBlock
        {
            Text = path,
            HorizontalAlignment = HorizontalAlignment.Left,
            FontSize = 12,
            FontWeight = Microsoft.UI.Text.FontWeights.Light,
            CharacterSpacing = App.GetCharacterSpacing(path, 60),
            Foreground = App.GetBrush("AppTextSecondaryBrush"),
            TextTrimming = TextTrimming.CharacterEllipsis,

            Margin = new Thickness(0, 4, 0, 0)
        };
        Grid.SetRow(pathText, 1);
        leftGrid.Children.Add(pathText);

        Grid.SetColumn(leftGrid, 0);
        mainGrid.Children.Add(leftGrid);


        var separator = new Border
        {
            Width = 2,
            VerticalAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(12, 16, 12, 16),
            Background = App.GetBrush(FilePathRunnable.IsRunnable(path, false) ? "AppBadgeGoldBrush" : "AppBorderBrush"),
            CornerRadius = new CornerRadius(1)
        };
        Grid.SetColumn(separator, 1);
        mainGrid.Children.Add(separator);
        _cardDividers[card] = separator;

        var rightPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 10
        };

        var launchBtn = new Button
        {
            Width = 44, Height = 44,
            Style = (Style)Application.Current.Resources["NovaraLaunchButtonStyle"],
            IsTabStop = true,
            Content = BuildLaunchIcon(out var launchCircle, out var launchTriangle)
        };
        launchBtn.Tapped += (_, e) => e.Handled = true;
        launchBtn.Click += (_, _) => LaunchCard(card, FilePathLaunchAction.Launch);

        launchBtn.PointerEntered += (_, _) => { if (!_invalidOpenCards.Contains(card)) AnimateLaunchCircle(launchCircle, 1.3); };
        launchBtn.PointerExited += (_, _) => { if (!_invalidOpenCards.Contains(card)) AnimateLaunchCircle(launchCircle, 1.0); };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(launchBtn, App.GetString("Path_Launch_Button"));
        rightPanel.Children.Add(launchBtn);
        _launchButtons[card] = launchBtn;
        _launchIconShapes[card] = (launchCircle, launchTriangle);

        Grid.SetColumn(rightPanel, 2);
        mainGrid.Children.Add(rightPanel);





        card.Child = mainGrid;
        card.IsTabStop = true;

        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
            card, string.IsNullOrWhiteSpace(name) ? path : name);
        card.Tapped += (_, _) =>
        {
            if (_dragging || _suppressCardTap) return;
            ShowConfigDialog(card);
        };
        card.KeyDown += (_, e) =>
        {
            if (e.Key == Windows.System.VirtualKey.Enter)
            {
                ShowConfigDialog(card);
                e.Handled = true;
            }
            else if (e.Key == Windows.System.VirtualKey.Application)
            {
                ShowCardMenu(card);
                e.Handled = true;
            }
        };
        AttachCardHoverEffect(card);
        AttachCardDrag(card);
        AttachCardContextMenu(card, pinIcon, starIcon);

        _pathCardData[card] = (name, path, note);
        _createdAt[card] = DateTime.Now;
        return card;
    }

    private async void FlashTextBox(TextBox tb)
    {
        if (_flashCtsMap.TryGetValue(tb, out var prev)) { prev.Cancel(); prev.Dispose(); }
        var cts = new System.Threading.CancellationTokenSource();
        _flashCtsMap[tb] = cts;

        var orig = _flashOriginalBgs.TryGetValue(tb, out var existing) ? existing : tb.Background;
        _flashOriginalBgs[tb] = orig;
        var dgc = ((SolidColorBrush)App.GetBrush("AppDangerTextBrush")).Color;
        tb.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(0x33, dgc.R, dgc.G, dgc.B));
        try { await System.Threading.Tasks.Task.Delay(600, cts.Token); }
        catch (System.Threading.Tasks.TaskCanceledException)
        {


            if (_flashCtsMap.TryGetValue(tb, out var cur) && !ReferenceEquals(cur, cts)) return;
            tb.Background = orig;
            _flashOriginalBgs.Remove(tb);
            _flashCtsMap.Remove(tb);
            return;
        }
        tb.Background = orig;
        _flashOriginalBgs.Remove(tb);
        _flashCtsMap.Remove(tb);
    }





    private void ShowDeleteConfirmDialog()
    {

        DialogUi.ShowOverlay(ContentRoot, _dialogGens, _dialogMap, DeleteConfirmOverlay, DeleteConfirmDialog, DeleteConfirmDialogTransform, _dialogWidthFit);
        DialogDepth.VeilShow();
    }

    private void HideDeleteConfirmDialog()
    {
        DialogDepth.VeilHide();
        DialogUi.HideOverlay(ContentRoot, _dialogGens, _dialogMap, DeleteConfirmOverlay, DeleteConfirmDialog, DeleteConfirmDialogTransform, () =>
        {


            if (DeleteConfirmOverlay.Visibility == Visibility.Visible) return;
            _pendingDeleteCard = null; _deleteConfirming = false;
        });
    }

    private void ReclampVisibleDialogs()
        => DialogUi.ReclampVisibleDialogs(ContentRoot, _dialogMap, _dialogScrollFit, _dialogWidthFit);

    private void DeleteConfirmClose_Click(object sender, RoutedEventArgs e) => HideDeleteConfirmDialog();
    private void DeleteCancel_Click(object sender, RoutedEventArgs e) => HideDeleteConfirmDialog();

    private void DeleteConfirmScrim_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, DeleteConfirmScrim)) HideDeleteConfirmDialog();
    }

    private bool _deleteConfirming;

    private void DeleteConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        if (_pendingDeleteCard == null) return;
        if (_deleteConfirming) return;
        _deleteConfirming = true;
        {
            _starredCards.Remove(_pendingDeleteCard);
            if (_pinnedCard == _pendingDeleteCard) { _pinnedCard = null; SyncPinEntity(); }
            _pinIcons.Remove(_pendingDeleteCard);
            _starIcons.Remove(_pendingDeleteCard);
            _pathCardData.Remove(_pendingDeleteCard);
            _pathEntries.Remove(_pendingDeleteCard);
            _launchButtons.Remove(_pendingDeleteCard);
            _launchIconShapes.Remove(_pendingDeleteCard);
            _cardDividers.Remove(_pendingDeleteCard);
            _pathStatusGens.Remove(_pendingDeleteCard);
            _cardBaseBorderColor.Remove(_pendingDeleteCard);
            _openButtons.Remove(_pendingDeleteCard);
            _copyButtons.Remove(_pendingDeleteCard);
            _invalidOpenCards.Remove(_pendingDeleteCard);
            _createdAt.Remove(_pendingDeleteCard);
            if (_propertyBreaths.TryGetValue(_pendingDeleteCard, out var delBreath)) { delBreath.Stop(); _propertyBreaths.Remove(_pendingDeleteCard); }
            _propertyTexts.Remove(_pendingDeleteCard);
            _openFileButtons.Remove(_pendingDeleteCard);
            _cardIsFile.Remove(_pendingDeleteCard);
            _cardIsFolder.Remove(_pendingDeleteCard);

            if (_cardIds.Remove(_pendingDeleteCard, out var delId))
            {
                var pe = App.Store?.Database.PathBackupItems.FirstOrDefault(x => x.Id == delId);
                if (pe != null) { pe.IsDeleted = true; pe.DeletedAt = DateTime.Now; pe.IsPinned = false; pe.IsStarred = false; }
            }
            var delCard = _pendingDeleteCard;

            App.PlayCardRemoval(PathList, delCard, _dragging, () =>
            {
                PersistOrderAndSave();
                ApplyCardFilters();
                SyncPathPropertyTargets();
                App.ShowToast(App.GetString("Common_Toast_Deleted"));
            });
        }
        HideDeleteConfirmDialog();
    }

    private void ReorderCards()
    {
        var children = PathList.Children.Cast<UIElement>().ToList();
        PathList.Children.Clear();
        if (_pinnedCard != null && children.Contains(_pinnedCard))
        {
            children.Remove(_pinnedCard);
            PathList.Children.Add(_pinnedCard);
        }
        foreach (var c in children) PathList.Children.Add(c);
    }





    private void AttachCardHoverEffect(Border card)
    {
        if (App.GetBrush("AppBorderBrush") is not SolidColorBrush borderBrush) return;
        var baseBorderColor = borderBrush.Color;
        _cardBaseBorderColor[card] = baseBorderColor;

        card.BorderBrush = new SolidColorBrush(baseBorderColor);
        card.PointerEntered += (_, _) =>
        {
            if (_dragging) return;

            var currentBase = _cardBaseBorderColor.TryGetValue(card, out var c) ? c : baseBorderColor;
            var hoverBorderColor = Windows.UI.Color.FromArgb(
                (byte)Math.Min(currentBase.A + 0x30, 0xFF),
                currentBase.R,
                currentBase.G,
                currentBase.B);
            if (card.BorderBrush is SolidColorBrush sb) sb.Color = hoverBorderColor;
            if (App.IsAnimationsEnabled && App.IsHoverLiftEnabled && card.RenderTransform is TranslateTransform t) { var la = new DoubleAnimation { To = -3, Duration = TimeSpan.FromMilliseconds(200), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }; var st = new Storyboard(); Storyboard.SetTarget(la, t); Storyboard.SetTargetProperty(la, "Y"); st.Children.Add(la); st.Begin(); }
        };
        card.PointerExited += (_, _) =>
        {
            if (_dragging) return;
            var currentBase = _cardBaseBorderColor.TryGetValue(card, out var c) ? c : baseBorderColor;
            if (card.BorderBrush is SolidColorBrush sb) sb.Color = currentBase;
            if (App.IsAnimationsEnabled && App.IsHoverLiftEnabled && card.RenderTransform is TranslateTransform t) { var la = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(300), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }; var st = new Storyboard(); Storyboard.SetTarget(la, t); Storyboard.SetTargetProperty(la, "Y"); st.Children.Add(la); st.Begin(); }
        };
    }



    private void AttachCardDrag(Border card)
    {
        bool armed = false;
        DispatcherTimer? timer = null;
        Point grabOffset = default;

        card.PointerPressed += (s, e) =>
        {
            if (_dragging) return;
            if (ReferenceEquals(_pinnedCard, card)) return;
            if (App.IsDescendantOfButton(e.OriginalSource as Microsoft.UI.Xaml.DependencyObject)) return;
            var pt = e.GetCurrentPoint(card);
            if (pt.Properties.IsRightButtonPressed || !pt.Properties.IsLeftButtonPressed) return;
            grabOffset = pt.Position;
            var pointer = e.Pointer;
            armed = true;

            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            timer.Tick += async (_, _) =>
            {
                timer.Stop(); timer = null;
                if (!armed || _dragging || !card.IsLoaded) { armed = false; return; }


                var rtb = new RenderTargetBitmap();
                try { await rtb.RenderAsync(card); } catch { armed = false; return; }
                if (!armed || _dragging || !card.IsLoaded) { armed = false; return; }
                BeginDrag(card, grabOffset, rtb);
                try { card.CapturePointer(pointer); } catch { }
            };
            timer.Start();
        };

        card.PointerMoved += (s, e) =>
        {
            if (_dragging)
            {
                if (ReferenceEquals(_dragCard, card)) UpdateDrag(e);
                return;
            }
            if (armed)
            {
                var pt = e.GetCurrentPoint(card);
                double dx = pt.Position.X - grabOffset.X, dy = pt.Position.Y - grabOffset.Y;
                if (dx * dx + dy * dy > 64) { armed = false; timer?.Stop(); timer = null; }
            }
        };



        card.PointerExited += (s, e) =>
        {
            if (_dragging) return;
            armed = false; timer?.Stop(); timer = null;
        };
        card.PointerReleased += (s, e) =>
        {
            if (_dragging && ReferenceEquals(_dragCard, card)) EndDrag();
            armed = false; timer?.Stop(); timer = null;
        };
        card.PointerCanceled += (s, e) =>
        {
            if (_dragging && ReferenceEquals(_dragCard, card)) EndDrag();
            armed = false; timer?.Stop(); timer = null;
        };
        card.PointerCaptureLost += (s, e) =>
        {
            if (_dragging && ReferenceEquals(_dragCard, card)) EndDrag();
            armed = false; timer?.Stop(); timer = null;
        };
    }

    private void BeginDrag(Border card, Point grabOffset, RenderTargetBitmap rtb)
    {
        _dragging = true;
        _dragCard = card;
        _grabOffset = grabOffset;
        _dropIndex = _dragOriginIndex = CountVisibleBeforeIn(card, PathList);
        _dropCache = null; _dropCacheDirty = true;

        App.StopCardEntrance(card);

        card.BorderBrush = new SolidColorBrush(
            _cardBaseBorderColor.TryGetValue(card, out var dragBase) ? dragBase : PaperTheme.BrandColor);
        card.BorderThickness = new Thickness(2);
        card.Opacity = 0.35;
        card.RenderTransform = new TranslateTransform();

        try
        {
            var ghost = new Image
            {
                Source = rtb,
                Width = card.ActualWidth,
                Height = card.ActualHeight,
                Opacity = 0.92,
            };
            var pos = card.TransformToVisual(ContentRoot).TransformPoint(new Point(0, 0));
            _dragGhost = ghost;
            DragLayer.Children.Add(ghost);
            Canvas.SetLeft(ghost, pos.X);
            Canvas.SetTop(ghost, pos.Y);
        }
        catch { _dragGhost = null; }
    }

    private void UpdateDrag(PointerRoutedEventArgs e)
    {
        if (_dragCard == null) return;
        var pos = e.GetCurrentPoint(ContentRoot).Position;
        _lastPointerInRoot = pos;
        if (_dragGhost != null)
        {
            Canvas.SetLeft(_dragGhost, pos.X - _grabOffset.X);
            Canvas.SetTop(_dragGhost, pos.Y - _grabOffset.Y);
        }
        var ptInList = e.GetCurrentPoint(PathList).Position;
        UpdateDropIndicator(ComputeDropIndex(ptInList));
        HandleAutoScroll(e);
    }

    private int ComputeDropIndex(Point ptInList)
    {


        if (_dropCache == null || _dropCacheDirty) RebuildDropCache();
        if (_dropCache == null) return 0;
        int count = 0;
        foreach (var (_, top, half) in _dropCache)
        {
            if (ptInList.Y < top + half) break;
            count++;
        }
        return count;
    }

    private void RebuildDropCache()
    {
        _dropCache = new List<(FrameworkElement fe, double top, double half)>();
        foreach (var child in PathList.Children)
        {
            if (ReferenceEquals(child, _dropIndicator)) continue;

            if (child is FrameworkElement fe && fe.Visibility == Visibility.Visible)
            {
                var top = fe.TransformToVisual(PathList).TransformPoint(new Point(0, 0)).Y;
                _dropCache.Add((fe, top, fe.ActualHeight / 2));
            }
        }
        _dropCacheDirty = false;
    }

    private void UpdateDropIndicator(int index)
    {


        index = Math.Max(index, _pinnedCard != null && _pinnedCard.Visibility == Visibility.Visible ? 1 : 0);

        if (index == _dragOriginIndex || index == _dragOriginIndex + 1)
        {
            if (_dropIndicator != null) { PathList.Children.Remove(_dropIndicator); _dropIndicator = null; }
            _dropIndex = _dragOriginIndex;
            _dropCacheDirty = true;
            return;
        }

        if (_dropIndex == index && _dropIndicator != null) return;

        if (_dropIndicator != null) PathList.Children.Remove(_dropIndicator);
        else _dropIndicator = CreateDropIndicator();
        if (_dropIndicatorBar != null)
        {

            var invalidDrag = _dragCard != null && _invalidOpenCards.Contains(_dragCard);
            _dropIndicatorBar.Background = new SolidColorBrush(invalidDrag
                ? ((SolidColorBrush)App.GetBrush("AppDangerTextBrush")).Color
                : PaperTheme.BrandColor);
        }
        PathList.Children.Insert(PhysicalIndexForVisibleSlotIn(index, PathList), _dropIndicator);
        _dropIndex = index;
        _dropCacheDirty = true;
    }

    private Border CreateDropIndicator()
    {
        var b = new Border { Height = 16, Background = new SolidColorBrush(Windows.UI.Color.FromArgb(0, 0, 0, 0)) };
        _dropIndicatorBar = new Border
        {
            Height = 2,
            CornerRadius = new CornerRadius(1),
            Background = new SolidColorBrush(PaperTheme.BrandColor),
            VerticalAlignment = VerticalAlignment.Center,
        };
        b.Child = _dropIndicatorBar;
        return b;
    }

    private void HandleAutoScroll(PointerRoutedEventArgs e)
    {
        var pt = e.GetCurrentPoint(PathScrollViewer).Position;
        double topZone = 40, bottomZone = 40;
        int dir = 0;
        if (pt.Y < topZone) dir = -1;
        else if (pt.Y > PathScrollViewer.ViewportHeight - bottomZone) dir = 1;

        if (dir == 0) { StopAutoScroll(); return; }
        _dropCacheDirty = true;
        _autoScrollDir = dir;
        StartAutoScroll();
    }

    private void StartAutoScroll()
    {
        if (_autoScrollActive) return;
        _autoScrollActive = true;
        _autoScrollFrame = 0;
        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering += OnAutoScrollRendering;
    }

    private void StopAutoScroll()
    {
        if (!_autoScrollActive) return;
        _autoScrollActive = false;
        Microsoft.UI.Xaml.Media.CompositionTarget.Rendering -= OnAutoScrollRendering;
        _autoScrollDir = 0;
    }

    private void OnAutoScrollRendering(object? sender, object e)
    {
        if (_dragCard == null || _autoScrollDir == 0) { StopAutoScroll(); return; }
        var newOffset = Math.Clamp(PathScrollViewer.VerticalOffset + _autoScrollDir * 8, 0, PathScrollViewer.ScrollableHeight);
        PathScrollViewer.ChangeView(null, newOffset, null, true);

        if (++_autoScrollFrame < 3) return;
        _autoScrollFrame = 0;
        var ptInList = ContentRoot.TransformToVisual(PathList).TransformPoint(_lastPointerInRoot);
        UpdateDropIndicator(ComputeDropIndex(ptInList));
    }

    private void EndDrag()
    {
        if (!_dragging || _dragCard == null) return;
        var card = _dragCard;
        _dragCard = null;
        _dragging = false;
        _suppressCardTap = true;
        DispatcherQueue.TryEnqueue(() => _suppressCardTap = false);

        int dropIndex = _dropIndex;

        if (_dragGhost != null) { DragLayer.Children.Remove(_dragGhost); _dragGhost = null; }
        if (_dropIndicator != null) { PathList.Children.Remove(_dropIndicator); _dropIndicator = null; }
        _dropCache = null;
        StopAutoScroll();


        var baseColor = _cardBaseBorderColor.TryGetValue(card, out var bc)
            ? bc
            : (App.GetBrush("AppBorderBrush") is SolidColorBrush ab ? ab.Color : Windows.UI.Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF));
        card.BorderBrush = new SolidColorBrush(baseColor);
        card.BorderThickness = new Thickness(1);
        card.Opacity = 1;



        int curVisible = CountVisibleBeforeIn(card, PathList);
        int dst = dropIndex > curVisible ? dropIndex - 1 : dropIndex;
        if (dst != curVisible)
        {
            PathList.Children.Remove(card);
            PathList.Children.Insert(PhysicalIndexForVisibleSlotIn(dst, PathList), card);

            PersistOrderAndSave();
        }
    }




    private int CountVisibleBeforeIn(FrameworkElement card, Panel container)
    {
        int n = 0;
        foreach (var child in container.Children)
        {
            if (ReferenceEquals(child, card)) break;
            if (ReferenceEquals(child, _dropIndicator)) continue;
            if (child is FrameworkElement fe && fe.Visibility == Visibility.Visible) n++;
        }
        return n;
    }



    private int PhysicalIndexForVisibleSlotIn(int visibleSlot, Panel container)
    {
        int seen = 0;
        var children = container.Children;
        for (int i = 0; i < children.Count; i++)
        {
            if (children[i] is FrameworkElement fe && fe.Visibility == Visibility.Visible)
            {
                if (seen == visibleSlot) return i;
                seen++;
            }
        }
        return children.Count;
    }

    private async void LaunchCard(Border card, FilePathLaunchAction action)
    {
        if (_invalidOpenCards.Contains(card))
        {
            App.ShowToast(App.GetString("Path_Invalid_OpenToast"), ToastTone.Error);
            return;
        }
        if (!_pathEntries.TryGetValue(card, out var entry)) return;




        bool? knownIsFolder = _cardIsFolder.Contains(card) ? true
            : _cardIsFile.Contains(card) ? false
            : (bool?)null;
        var launchPath = GetLivePathForCard(card) ?? entry.Path;



        var (result, fellBack) = await System.Threading.Tasks.Task.Run(() =>
        {
            bool isFolder = knownIsFolder ?? Directory.Exists(launchPath);
            var plan = FilePathLaunchPlan.Build(entry, action, isFolder);
            return (Result: FilePathLauncher.Run(entry, plan, isFolder), FellBack: plan.WorkingDirectoryFellBack);
        });




        var showWorkingDirFallback = fellBack && !FilePathLauncher.IsShortcut(entry.Path);
        switch (result.Outcome)
        {
            case FilePathLaunchOutcome.Started:
                if (showWorkingDirFallback)
                    App.ShowToast(App.GetString("Path_Config_WorkingDirFallback"));
                break;
            case FilePathLaunchOutcome.FileMissing:
                App.ShowToast(App.GetString("Path_Launch_FileMissing"), ToastTone.Error);
                break;
            case FilePathLaunchOutcome.NoAssociation:
                App.ShowToast(App.GetString("Path_Launch_NoAssociation"), ToastTone.Error);
                break;
            case FilePathLaunchOutcome.ElevationCancelled:
                App.ShowToast(App.GetString("Path_Launch_ElevationCancelled"), ToastTone.Error);
                break;
            case FilePathLaunchOutcome.NotLaunchable:
                App.ShowToast(App.GetString("Path_Launch_NotLaunchable"), ToastTone.Error);
                break;
            default:
                App.ShowToast(App.GetString("Path_Launch_Failed"), ToastTone.Error);
                break;
        }
    }

    private async void OpenPathLocation(Border card, string path)
    {
        if (_invalidOpenCards.Contains(card))
        {
            App.ShowToast(App.GetString("Path_Invalid_OpenToast"), ToastTone.Error);
            return;
        }

        bool isDir;
        try
        {
            isDir = await System.Threading.Tasks.Task.Run(() =>
            {
                try { return Directory.Exists(path); }
                catch { return false; }
            });
        }
        catch { isDir = false; }

        try
        {
            var info = isDir
                ? new System.Diagnostics.ProcessStartInfo { FileName = path, UseShellExecute = true }
                : new System.Diagnostics.ProcessStartInfo { FileName = "explorer.exe", Arguments = $"/select,\"{path}\"", UseShellExecute = true };
            System.Diagnostics.Process.Start(info);
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            App.ShowToast(App.GetString("OpenFile_Fail"), ToastTone.Error);
            System.Diagnostics.Debug.WriteLine($"open path location failed: {ex.Message}");
        }
    }

    private void CopyPath(string path)
    {
        var pkg = new Windows.ApplicationModel.DataTransfer.DataPackage();
        pkg.SetText(path);
        try
        {
            Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(pkg);
            App.ShowToast(App.GetString("Common_Toast_Copied"));
        }
        catch
        {
            App.ShowToast(App.GetString("Common_Toast_CopyFail"), ToastTone.Error);
        }
    }

    private void ShowCardMenu(Border card)
    {
        if (!_pinIcons.TryGetValue(card, out var pin) || !_starIcons.TryGetValue(card, out var star)) return;
        var menu = BuildPathCardContextMenu(card, pin, star);
        menu.ShowAt(card, new Windows.Foundation.Point(0, 0));
    }

    private static Viewbox BuildLaunchIcon(
        out Microsoft.UI.Xaml.Shapes.Path circle,
        out Microsoft.UI.Xaml.Shapes.Path triangle)
    {
        var cv = Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue;
        var brush = new SolidColorBrush(PaperTheme.BrandColor);
        circle = new Microsoft.UI.Xaml.Shapes.Path
        {
            Data = (Geometry)cv(typeof(Geometry), IconData.LaunchCircle),
            Fill = brush,


            RenderTransform = new ScaleTransform { CenterX = 512, CenterY = 512 }
        };
        triangle = new Microsoft.UI.Xaml.Shapes.Path
        {
            Data = (Geometry)cv(typeof(Geometry), IconData.LaunchTriangle),
            Fill = brush,

            RenderTransform = new ScaleTransform { ScaleX = 2.0 / 3.0, ScaleY = 2.0 / 3.0, CenterX = 512, CenterY = 512 }
        };


        var hitDisc = new Microsoft.UI.Xaml.Shapes.Ellipse
        {
            Width = 1024,
            Height = 1024,
            Fill = new SolidColorBrush(Microsoft.UI.Colors.Transparent)
        };
        var canvas = new Canvas { Width = 1024, Height = 1024 };
        canvas.Children.Add(hitDisc);
        canvas.Children.Add(circle);
        canvas.Children.Add(triangle);
        return new Viewbox
        {
            Width = 28,
            Height = 28,
            Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
            Child = canvas
        };
    }

    private static void AnimateLaunchCircle(Microsoft.UI.Xaml.Shapes.Path circle, double to)
    {
        if (circle.RenderTransform is not ScaleTransform scale) return;
        if (!App.IsAnimationsEnabled)
        {
            scale.ScaleX = to;
            scale.ScaleY = to;
            return;
        }
        var sb = new Storyboard();
        foreach (var property in new[] { "ScaleX", "ScaleY" })
        {
            var animation = new DoubleAnimation
            {
                To = to,

                Duration = new Duration(TimeSpan.FromMilliseconds(Services.Motion.LaunchHoverMs)),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            Storyboard.SetTarget(animation, scale);
            Storyboard.SetTargetProperty(animation, property);
            sb.Children.Add(animation);
        }
        sb.Begin();
    }

    private void SetPathStatus(Border card, bool isValid)
    {

        var color = isValid
            ? PaperTheme.BrandColor
            : ((SolidColorBrush)App.GetBrush("AppDangerTextBrush")).Color;
        _cardBaseBorderColor[card] = color;
        card.BorderBrush = new SolidColorBrush(color);



        var btnColor = Windows.UI.Color.FromArgb(0x99, color.R, color.G, color.B);



        var targetStyle = (Style)Application.Current.Resources[isValid ? "NovaraCardActionButtonStyle" : "NovaraCardActionButtonDangerStyle"];

        if (isValid) _invalidOpenCards.Remove(card);
        else _invalidOpenCards.Add(card);
        if (_openButtons.TryGetValue(card, out var ob))
        {
            if (!ReferenceEquals(ob.Style, targetStyle)) ob.Style = targetStyle;
            ob.BorderBrush = new SolidColorBrush(btnColor);
        }
        if (_copyButtons.TryGetValue(card, out var cb))
        {
            if (!ReferenceEquals(cb.Style, targetStyle)) cb.Style = targetStyle;
            cb.BorderBrush = new SolidColorBrush(btnColor);
        }
        if (_openFileButtons.TryGetValue(card, out var of))
        {
            if (!ReferenceEquals(of.Style, targetStyle)) of.Style = targetStyle;
            of.BorderBrush = new SolidColorBrush(btnColor);
        }
        if (_launchIconShapes.TryGetValue(card, out var icon))
        {
            var brush = new SolidColorBrush(color);
            icon.circle.Fill = brush;
            icon.triangle.Fill = brush;
            if (!isValid) AnimateLaunchCircle(icon.circle, 1.0);
        }
        RefreshRunnableDivider(card);
    }


    private void RefreshRunnableDivider(Border card)
    {
        if (!_cardDividers.TryGetValue(card, out var divider)) return;


        var data = new { path = GetLivePathForCard(card) };
        var runnable = !string.IsNullOrWhiteSpace(data.path)
            && FilePathRunnable.IsRunnable(data.path, _cardIsFolder.Contains(card));
        divider.Background = App.GetBrush(runnable ? "AppBadgeGoldBrush" : "AppBorderBrush");
    }


    private void SetCardIsFile(Border card, bool isFile)
    {


        if (!_invalidOpenCards.Contains(card))
        {
            if (isFile) { _cardIsFile.Add(card); _cardIsFolder.Remove(card); }
            else { _cardIsFile.Remove(card); _cardIsFolder.Add(card); }
        }
        if (_openFileButtons.TryGetValue(card, out var b))
            b.Visibility = (isFile && !_invalidOpenCards.Contains(card)) ? Visibility.Visible : Visibility.Collapsed;
        RefreshRunnableDivider(card);
    }


    private void HookCardActionButtonHover(Button btn, Border card)
    {
        btn.PointerEntered += (_, _) =>
        {
            if (!btn.IsEnabled) return;
            if (_cardBaseBorderColor.TryGetValue(card, out var c))
                btn.BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(0xCC, c.R, c.G, c.B));
        };
        btn.PointerExited += (_, _) =>
        {
            if (!btn.IsEnabled) return;
            if (_cardBaseBorderColor.TryGetValue(card, out var c))
                btn.BorderBrush = new SolidColorBrush(Windows.UI.Color.FromArgb(0x99, c.R, c.G, c.B));
        };
    }







    private void RenderPathProperty(Border card)
    {
        if (!_propertyTexts.TryGetValue(card, out var tb)) return;
        if (!PathPropertyService.IsFeatureEnabled()) return;

        var livePath = GetLivePathForCard(card);
        if (string.IsNullOrWhiteSpace(livePath))
        {
            tb.Text = "";
            ToolTipService.SetToolTip(tb, null);
            SetPropertyBreath(card, false);
            return;
        }
        bool has = PathPropertyService.TryGet(livePath, out var result, out var scanning, out var lb, out var lf, out var lfo);
        if (!has || (result == null && !scanning))
        {

            SetPropertyBreath(card, false);
            ApplyPropertySlots(tb, "…", "…", "…", App.GetString("Path_Prop_Scanning"));
            return;
        }
        if (scanning)
        {
            SetPropertyBreath(card, true);
            ApplyPropertySlots(tb,
                PathPropertyFormatter.FormatSize(lb),
                PathPropertyFormatter.FormatCount(lf),
                PathPropertyFormatter.FormatCount(lfo),
                App.GetString("Path_Prop_Scanning"));
            return;
        }
        SetPropertyBreath(card, false);
        var r = result!;
        bool invalid = r.State != PathPropertyState.Ready;
        ApplyPropertySlots(tb,
            invalid ? "-" : PathPropertyFormatter.FormatSize(r.Bytes ?? 0),
            invalid || r.Files is null ? "-" : PathPropertyFormatter.FormatCount(r.Files.Value),
            invalid || r.Folders is null ? "-" : PathPropertyFormatter.FormatCount(r.Folders.Value),
            BuildPropertyTooltip(r));
    }

    private void ApplyPropertySlots(TextBlock tb, string size, string files, string folders, string tooltip)
    {
        tb.Text = $"{App.GetString("Path_Prop_Size")} {size} · {App.GetString("Path_Prop_Files")} {files} · {App.GetString("Path_Prop_Folders")} {folders}";

        var tip = new ToolTip { Content = tooltip, Style = (Style)Application.Current.Resources["BrandToolTipStyle"] };
        ToolTipService.SetToolTip(tb, tip);
    }



    private static string BuildPropertyTooltip(PathPropertyResult r)
    {
        if (r.State == PathPropertyState.Unavailable) return App.GetString("Path_Prop_Network");
        if (r.State != PathPropertyState.Ready) return App.GetString("Path_Prop_Invalid");
        var parts = new List<string> { $"{PathPropertyFormatter.FormatCount(r.Bytes ?? 0)} {App.GetString("Path_Prop_Bytes")}" };
        if (r.CreatedAtUtc is { } c) parts.Add($"{App.GetString("Path_Prop_Created")} {c:g}");
        if (r.ModifiedAtUtc is { } m) parts.Add($"{App.GetString("Path_Prop_Modified")} {m:g}");
        if (r.IsReadOnly) parts.Add(App.GetString("Path_Prop_ReadOnly"));
        if (r.IsHidden) parts.Add(App.GetString("Path_Prop_Hidden"));
        return string.Join("\n", parts);
    }


    private void OnPathPropertyUpdated(PathPropertyUpdate update)
    {
        _ = DispatcherQueue.TryEnqueue(() =>
        {
            Border? card = null;
            foreach (var kv in _cardIds)
                if (kv.Value == update.Id) { card = kv.Key; break; }
            if (card == null || !_propertyTexts.TryGetValue(card, out var tb)) return;
            if (update.Phase == PathPropertyPhase.Completed)
            {
                RenderPathProperty(card);
            }
            else
            {
                SetPropertyBreath(card, true);
                ApplyPropertySlots(tb,
                    PathPropertyFormatter.FormatSize(update.LiveBytes),
                    PathPropertyFormatter.FormatCount(update.LiveFiles),
                    PathPropertyFormatter.FormatCount(update.LiveFolders),
                    App.GetString("Path_Prop_Scanning"));
            }
        });
    }



    private void OnPathPropertyFeatureToggled(bool enabled)
    {
        _ = DispatcherQueue.TryEnqueue(() =>
        {
            foreach (var kv in _propertyTexts)
            {
                kv.Value.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
            }
            if (!enabled) { StopAllPropertyBreaths(); return; }
            foreach (var child in PathList.Children)
                if (child is Border b) RenderPathProperty(b);
            SyncPathPropertyTargets();
            PathPropertyService.RefreshAll();
        });
    }




    private void SetPropertyBreath(Border card, bool on)
    {
        if (_propertyBreaths.TryGetValue(card, out var existing))
        {
            existing.Stop();
            _propertyBreaths.Remove(card);
            if (_propertyTexts.TryGetValue(card, out var stopped)) stopped.Opacity = 1.0;
        }
        if (!on || !App.IsAnimationsEnabled) return;
        if (!_propertyTexts.TryGetValue(card, out var tb)) return;
        var anim = new DoubleAnimation
        {
            To = 0.6,
            Duration = new Duration(TimeSpan.FromMilliseconds(1400)),
            AutoReverse = true,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
            RepeatBehavior = RepeatBehavior.Forever
        };
        Storyboard.SetTarget(anim, tb);
        Storyboard.SetTargetProperty(anim, "Opacity");
        var board = new Storyboard();
        board.Children.Add(anim);
        _propertyBreaths[card] = board;
        board.Begin();
    }

    private void StopAllPropertyBreaths()
    {
        foreach (var sb in _propertyBreaths.Values) sb.Stop();
        _propertyBreaths.Clear();
        foreach (var tb in _propertyTexts.Values) tb.Opacity = 1.0;
    }



    private void SyncPathPropertyTargets()
    {
        var items = new List<(Guid, string)>();


        var hidden = new HashSet<Guid>();
        foreach (var child in PathList.Children)
        {
            if (child is Border b && _cardIds.TryGetValue(b, out var id))
            {

                var livePath = GetLivePathForCard(b);
                if (string.IsNullOrWhiteSpace(livePath)) continue;
                items.Add((id, livePath));
                if (b.Visibility != Visibility.Visible) hidden.Add(id);
            }
        }
        PathPropertyService.SetTargets(items, visibleFirst: true, hidden);
    }



    private string? GetLivePathForCard(Border card)
    {
        if (_cardIds.TryGetValue(card, out var id))
        {
            var live = App.Store?.Database.PathBackupItems.FirstOrDefault(x => x.Id == id);
            if (live != null && !string.IsNullOrWhiteSpace(live.Path)) return live.Path;
        }
        if (_pathEntries.TryGetValue(card, out var entry) && !string.IsNullOrWhiteSpace(entry.Path)) return entry.Path;
        return null;
    }

    private void AttachCardContextMenu(Border card, Viewbox pinIcon, Viewbox starIcon)
    {
        card.ContextRequested += (s, e) =>
        {
            e.Handled = true;
            var pos = e.TryGetPosition(card, out var p) ? p : new Windows.Foundation.Point(0, 0);

            App.ShowContextMenuDeferred(card, pos, () => BuildPathCardContextMenu(card, pinIcon, starIcon));
        };
    }

    private MenuFlyout BuildPathCardContextMenu(Border card, Viewbox pinIcon, Viewbox starIcon)
    {
        var cv = Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue;
        var menu = new MenuFlyout();
        menu.MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"];

        _pathEntries.TryGetValue(card, out var pathEntry);

        var runAdminItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Path_Menu_RunAsAdmin"),
            Icon = new PathIcon
            {
                Data = App.CreateGeometry(IconData.AdminRun),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };
        runAdminItem.Click += (_, _) => LaunchCard(card, FilePathLaunchAction.RunAsAdministrator);

        var runArgsItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Path_Menu_RunWithArgs"),
            Icon = new PathIcon
            {
                Data = (Geometry)cv(typeof(Geometry), IconData.OpenFile),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };
        runArgsItem.Click += (_, _) => LaunchCard(card, FilePathLaunchAction.RunWithArguments);

        var openLocationItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Path_OpenLocation_Button"),
            Icon = new PathIcon
            {
                Data = (Geometry)cv(typeof(Geometry), IconData.OpenFolder),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };
        openLocationItem.Click += (_, _) =>
        {
            var livePath = GetLivePathForCard(card);
            if (!string.IsNullOrWhiteSpace(livePath)) OpenPathLocation(card, livePath);
        };

        var copyPathItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Path_Menu_CopyPath"),
            Icon = new PathIcon
            {
                Data = (Geometry)cv(typeof(Geometry), IconData.CopyPath),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };
        copyPathItem.Click += (_, _) =>
        {
            var livePath = GetLivePathForCard(card);
            if (!string.IsNullOrWhiteSpace(livePath)) CopyPath(livePath);
        };

        var configItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Path_Menu_Configure"),
            Icon = new PathIcon
            {
                Data = App.CreateGeometry(string.Join(" ", IconData.ModelManage)),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };
        configItem.Click += (_, _) => ShowConfigDialog(card);

        var starItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = _starredCards.Contains(card) ? App.GetString("Menu_Unstar") : App.GetString("Menu_Star"),
            Icon = new PathIcon
            {
                Data = (Geometry)cv(typeof(Geometry), _starredCards.Contains(card) ? IconData.Unstar : IconData.Star),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };
        starItem.Click += (_, _) =>
        {
            if (_starredCards.Contains(card)) { _starredCards.Remove(card); starIcon.Visibility = Visibility.Collapsed; }
            else { _starredCards.Add(card); starIcon.Visibility = Visibility.Visible; }
            SyncStarEntity(card);
            App.Store?.SaveAsync();
        };

        var pinItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = _pinnedCard == card ? App.GetString("Menu_Unpin") : App.GetString("Menu_Pin"),
            Icon = new PathIcon
            {
                Data = (Geometry)cv(typeof(Geometry), _pinnedCard == card ? IconData.Unpin : IconData.Pin),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };
        pinItem.Click += (_, _) =>
        {
            if (_pinnedCard == card) { _pinnedCard = null; pinIcon.Visibility = Visibility.Collapsed; }
            else { if (_pinnedCard != null && _pinIcons.TryGetValue(_pinnedCard, out var oldPi)) oldPi.Visibility = Visibility.Collapsed; _pinnedCard = card; pinIcon.Visibility = Visibility.Visible; }
            SyncPinEntity();
            ReorderCards();
            PersistOrderAndSave();
        };

        var checkItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Menu_DetectPath"),
            Icon = new PathIcon
            {
                Data = (Geometry)cv(typeof(Geometry), IconData.RefreshPaths),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };
        checkItem.Click += (_, _) =>
        {


            var data = new { path = GetLivePathForCard(card) };
            if (string.IsNullOrWhiteSpace(data.path))
            {
                App.ShowToast(App.GetString("Path_Toast_NoCheckable"), ToastTone.Error);
                return;
            }


            ProbePathStatusAsync(card, data.path);
            App.ShowToast(App.GetString("Common_Toast_Detected"));
        };

        var editItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Menu_Edit"),
            Icon = new PathIcon
            {
                Data = MakeGroup(IconData.Edit),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };
        editItem.Click += (_, _) =>
        {


            if (!_cardIds.TryGetValue(card, out var editId)) return;
            var live = App.Store?.Database.PathBackupItems.FirstOrDefault(x => x.Id == editId);
            if (live is null) return;
            _editingPathCard = card;
            NewPathDialogTitle.Text = App.GetString("Path_Edit_Title");
            NewPathNameBox.Text = live.Name;
            NewPathInputBox.Text = live.Path;
            NewPathNoteBox.Text = live.Note;


            _editPathOrigName = (live.Name ?? "").Trim();
            _editPathOrigPath = (live.Path ?? "").Trim().Trim('"');
            _editPathOrigNote = (live.Note ?? "").Trim();
            ShowNewPathDialog(true);
        };

        var sep = new MenuFlyoutSeparator();

        var deleteItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Menu_Delete"),
            Foreground = App.GetBrush("AppDangerTextBrush"),
            Icon = new PathIcon
            {
                Data = App.CreateGeometry(IconData.SoftDelete),
                Foreground = App.GetBrush("AppDangerTextBrush")
            }
        };
        deleteItem.Click += (_, _) =>
        {
            _pendingDeleteCard = card;
            ShowDeleteConfirmDialog();
        };

        menu.Items.Add(runAdminItem);
        if (pathEntry != null && !string.IsNullOrWhiteSpace(pathEntry.LaunchArguments))
            menu.Items.Add(runArgsItem);
        menu.Items.Add(openLocationItem);
        menu.Items.Add(copyPathItem);
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(configItem);
        menu.Items.Add(editItem);
        menu.Items.Add(pinItem);
        menu.Items.Add(starItem);
        menu.Items.Add(checkItem);
        menu.Items.Add(sep);
        menu.Items.Add(deleteItem);
        return menu;
    }





    private MenuFlyout BuildEmptyAreaMenu()
    {
        var cv = Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue;
        var menu = new MenuFlyout();
        menu.MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"];

        var newItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Menu_New_Path"),
            Icon = new PathIcon
            {
                Data = App.CreateGeometry(IconData.NavFile),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };
        newItem.Click += (_, _) => ShowNewPathDialog();

        var checkItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Menu_DetectPath"),
            Icon = new PathIcon
            {
                Data = (Geometry)cv(typeof(Geometry), IconData.RefreshPaths),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };

        checkItem.Click += async (_, _) =>
        {

            var checkedCount = await CheckAllPaths();
            if (checkedCount == 0)
                App.ShowToast(App.GetString("Path_Toast_NoCheckable"), ToastTone.Error);
            else
                App.ShowToast(App.GetString("Common_Toast_Detected"));
        };

        menu.Items.Add(newItem);
        menu.Items.Add(checkItem);
        return menu;
    }

    private System.Threading.CancellationTokenSource? _pathCheckCts;




    private long _pathStatusGenSeq;
    private readonly Dictionary<Border, long> _pathStatusGens = new();

    private long ClaimPathStatusGen(Border card)
    {
        var gen = ++_pathStatusGenSeq;
        _pathStatusGens[card] = gen;
        return gen;
    }

    private bool IsPathStatusCurrent(Border card, long gen)
        => _pathStatusGens.TryGetValue(card, out var current) && current == gen;














    private async void ProbePathStatusAsync(Border card, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        var gen = ClaimPathStatusGen(card);
        bool isValid;
        bool isFile;
        try
        {
            (isValid, isFile) = await System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    bool file = File.Exists(path);
                    return (file || Directory.Exists(path), file);
                }
                catch { return (false, false); }
            });
        }
        catch { return; }
        if (!PathList.Children.Contains(card) || !IsPathStatusCurrent(card, gen)) return;
        SetPathStatus(card, isValid);
        SetCardIsFile(card, isFile);
    }

    private Task<int> CheckAllPaths()
        => CheckPaths(PathList.Children.OfType<Border>().Where(c => c.Visibility == Visibility.Visible));



    private async Task<int> CheckPaths(IEnumerable<Border> candidates)
    {


        _pathCheckCts?.Cancel();
        _pathCheckCts?.Dispose();
        var cts = _pathCheckCts = new System.Threading.CancellationTokenSource();
        var ct = cts.Token;

        var targets = new List<(Border Card, string Path, long Gen)>();
        foreach (var card in candidates)
        {
            var livePath = GetLivePathForCard(card);
            if (!string.IsNullOrWhiteSpace(livePath))
                targets.Add((card, livePath, ClaimPathStatusGen(card)));
        }
        if (targets.Count == 0) return 0;

        var results = new List<(Border Card, bool IsValid, bool IsFile, long Gen)>();
        try
        {
            await System.Threading.Tasks.Task.Run(() =>
            {
                foreach (var (card, path, gen) in targets)
                {
                    if (ct.IsCancellationRequested) return;
                    bool isValid;
                    bool isFile;
                    try
                    {
                        bool file = File.Exists(path);
                        isValid = file || Directory.Exists(path);
                        isFile = file;
                    }
                    catch { isValid = false; isFile = false; }
                    results.Add((card, isValid, isFile, gen));
                }
            });
        }
        catch (System.OperationCanceledException) { }




        foreach (var (card, isValid, isFile, gen) in results)

            if (PathList.Children.Contains(card) && IsPathStatusCurrent(card, gen))
            {
                SetPathStatus(card, isValid);
                SetCardIsFile(card, isFile);
            }


        var completedCards = results.Select(r => r.Card).ToHashSet();
        var retryCards = targets.Where(t => !completedCards.Contains(t.Card)
                                            && PathList.Children.Contains(t.Card)
                                            && t.Card.Visibility == Visibility.Visible
                                            && IsPathStatusCurrent(t.Card, t.Gen))
                                .Select(t => t.Card).ToList();
        if (retryCards.Count > 0 && IsLoaded)
            DispatcherQueue.TryEnqueue(() => _ = CheckPaths(retryCards));
        return targets.Count;
    }

    private GeometryGroup MakeGroup(string[] paths)
    {
        var cv = Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue;
        var group = new GeometryGroup();
        foreach (var p in paths)
            group.Children.Add((Geometry)cv(typeof(Geometry), p));
        return group;
    }

    private void Page_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Escape) return;
        if (DeleteConfirmOverlay.Visibility == Visibility.Visible) { HideDeleteConfirmDialog(); e.Handled = true; return; }
        if (ConfigOverlay.Visibility == Visibility.Visible) { HideConfigDialog(); e.Handled = true; return; }
        if (NewPathOverlay.Visibility == Visibility.Visible) { HideNewPathDialog(); e.Handled = true; return; }
    }

    private void RootGrid_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {

        if (!args.TryGetPosition(sender, out var point)) point = new Windows.Foundation.Point(0, 0);
        App.ShowContextMenuDeferred(ContentRoot, point, BuildEmptyAreaMenu);
    }
}

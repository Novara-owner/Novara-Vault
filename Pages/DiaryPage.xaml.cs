using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI;
using Windows.Foundation;
using Novara.Models;
using Novara.Services;
using WinRT.Interop;
using System.IO;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;

namespace Novara.Pages;

public sealed partial class DiaryPage : Page
{
    private readonly MenuFlyout _emptyAreaMenu;
    private readonly MenuFlyout _cardContextMenu;
    private MenuFlyoutItem? _cardPinItem;
    private MenuFlyoutItem? _cardStarItem;
    private MenuFlyoutItem? _cardExportItem;
    private MenuFlyoutItem? _cardExportNoImageItem;
    private MenuFlyoutItem? _cardExportImageItem;
    private DiaryEntry? _currentMenuTarget;
    private bool _hasLoaded;
    private bool _entrancePlayed;
    private string _currentFilter = "all";
    private CancellationTokenSource? _loadCts;

    private readonly List<DiaryEntry> _diaries;

    private readonly Dictionary<DiaryEntry, Viewbox> _diaryPinIcons = new();
    private readonly Dictionary<DiaryEntry, Viewbox> _diaryStarIcons = new();


    private readonly System.Collections.Generic.Dictionary<Grid, int> _dialogGens = new();
    private readonly System.Collections.Generic.Dictionary<Grid, Border> _dialogMap = new();
    private readonly DialogUi.DialogWidthFit _dialogWidthFit = new();
    private readonly DialogUi.DialogScrollFit _dialogScrollFit = new();


    private Border? _dragCard;
    private bool _dragging;
    private DateTime _dragEndTime;
    private bool _persistOrderAfterRender;
    private Border? _dragEndCard;
    private Point _grabOffset;
        private Image? _dragGhost;
        private Border? _dropIndicator;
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
        await Services.SmoothScroller.ScrollToTopAsync(DiaryScrollViewer);
    }

    public DiaryPage()
    {
        InitializeComponent();
        App.ApplyAutomationNames(this);
        Novara.Services.DialogDepth.AttachContainer((Grid)Content);
        KeyDown += Page_KeyDown;

        _diaries = (App.Store?.Database.DiaryItems ?? new List<DiaryEntry>()).Where(x => !x.IsDeleted && x.PurgedAt == default).ToList();
        _emptyAreaMenu = BuildEmptyAreaMenu();
        _cardContextMenu = BuildCardContextMenu();
        RootGrid.SizeChanged += (_, _) => ReclampVisibleDialogs();

        DeleteConfirmOverlay.ContextRequested += (_, e) => e.Handled = true;

        Loaded += Page_Loaded;

        Unloaded += (_, _) =>
        {



            _loadCts?.Cancel();
            _dialogGens.Clear(); _dialogMap.Clear();
            DeleteConfirmOverlay.Visibility = Visibility.Collapsed;
            _currentMenuTarget = null;
            DialogDepth.VeilClear();

            ResetDragState();
        };
    }




    private void ResetDragState()
    {
        if (_dragCard != null) { _dragCard.BorderBrush = new SolidColorBrush(App.GetBrush("AppBorderBrush").Color); _dragCard.BorderThickness = new Thickness(1); _dragCard.Opacity = 1; }
        _dragging = false; _dragCard = null;
        if (_dragGhost != null) { DragLayer.Children.Remove(_dragGhost); _dragGhost = null; }
        if (_dropIndicator != null) { DiaryList.Children.Remove(_dropIndicator); _dropIndicator = null; }
        StopAutoScroll();
    }

    private void Page_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Escape) return;
        if (DeleteConfirmOverlay.Visibility == Visibility.Visible) { CloseDeleteConfirmDialog(); e.Handled = true; }
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {


        if (!_hasLoaded) RefreshDiaryList();
    }


    public void StealFocus() => FocusSink.Focus(FocusState.Programmatic);

    public async void RefreshDiaryList()
    {






        ResetDragState();






        _hasLoaded = false;


        _loadCts?.Cancel();
        var cts = _loadCts = new CancellationTokenSource();
        var token = cts.Token;

        double savedOffset = DiaryScrollViewer.VerticalOffset;

        _diaryPinIcons.Clear();
        _diaryStarIcons.Clear();
        DiaryList.Children.Clear();
        EmptyHint.Visibility = Visibility.Collapsed;




        var diaries = _diaries.Where(d => !d.IsDeleted && d.PurgedAt == default).ToList();
        if (diaries.Count == 0) { cts.Dispose(); _loadCts = null; _hasLoaded = true;


            if (_persistOrderAfterRender) { _persistOrderAfterRender = false; PersistDiaryOrder(); }
            UpdateEmptyHint();
            if (savedOffset > 0) DiaryScrollViewer.ChangeView(null, savedOffset, null, true);
            return;
        }

        var sorted = diaries
            .OrderByDescending(d => d.IsPinned)
            .ThenByDescending(d => d.IsPinned ? (d.PinnedAt ?? d.ModifiedAt) : DateTime.MinValue)
            .ThenBy(d => d.Order <= 0 ? int.MaxValue : d.Order)
            .ThenByDescending(d => d.ModifiedAt)
            .ToList();

        bool playEntrance = !_entrancePlayed;
        int entIdx = 0;

        try
        {
            await ChunkedRender.RunAsync(sorted.Count, 8, DispatcherQueue, (s, e) =>
            {
                for (int i = s; i < e; i++)
                {
                    if (token.IsCancellationRequested) return;
                    var card = BuildDiaryCard(sorted[i], i);
                    DiaryList.Children.Add(card);
                    if (playEntrance && entIdx < 10) App.PlayCardEntrance(card, entIdx); entIdx++;
                }
            }, token);
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex)
        {



            System.Diagnostics.Debug.WriteLine($"记录页列表渲染失败（页面将被重建）: {ex}");
            App.MainWindow?.RetireTabPage(typeof(DiaryPage));
            return;
        }
        finally
        {






            cts.Dispose();
            if (ReferenceEquals(_loadCts, cts)) _loadCts = null;
        }

        if (token.IsCancellationRequested) return;
        _hasLoaded = true;
        _entrancePlayed = true;
        if (ReferenceEquals(_loadCts, cts)) _loadCts = null;
        if (_persistOrderAfterRender) { _persistOrderAfterRender = false; PersistDiaryOrder(); }
        SetFilter(_currentFilter);
        UpdateEmptyHint();
        if (savedOffset > 0) DiaryScrollViewer.ChangeView(null, savedOffset, null, true);
    }

    private Border BuildDiaryCard(DiaryEntry entry, int index)
    {
        var card = new Border
        {
            CornerRadius = new CornerRadius(12),
            Background = App.GetBrush("AppSurfaceOverlayBrush"),
            BorderBrush = App.GetBrush("AppBorderBrush"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(20, 12, 20, 12),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            RenderTransform = new TranslateTransform(),
            Tag = entry
        };

        AttachCardHover(card);


        card.IsTabStop = true;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(card, App.DiaryTitleText(entry.Title));
        card.KeyDown += (_, e) =>
        {
            if (e.Key is not (Windows.System.VirtualKey.Enter or Windows.System.VirtualKey.Space)) return;
            e.Handled = true;
            if (ReferenceEquals(card, _dragEndCard) && (DateTime.Now - _dragEndTime).TotalMilliseconds < 300) return;
            App.MainWindow?.NavigateToEditor(entry);
        };

        card.Tapped += (s, _) =>
        {


            if (ReferenceEquals(s, _dragEndCard) && (DateTime.Now - _dragEndTime).TotalMilliseconds < 300) return;
            App.MainWindow?.NavigateToEditor(entry);
        };

        card.ContextRequested += (s, e) =>
        {
            e.Handled = true;
            var pos = e.TryGetPosition(card, out var p) ? p : new Windows.Foundation.Point(0, 0);

            App.ShowContextMenuDeferred(card, pos, () =>
            {
                _currentMenuTarget = entry;
                UpdatePinStarMenuItems(entry);
                return _cardContextMenu;
            });
        };

        var innerGrid = new Grid();
        innerGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        innerGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var titleRow = new Grid();
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleText = new TextBlock
        {

            Text = App.DiaryTitleText(entry.Title),
            FontSize = 14,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            CharacterSpacing = App.GetCharacterSpacing(App.DiaryTitleText(entry.Title), 180),
            Foreground = App.GetBrush("AppTextPrimaryBrush"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(titleText, 0);
        titleRow.Children.Add(titleText);

        var iconStack = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Spacing = 4,
            Margin = new Thickness(12, 0, 0, 0)
        };
        Grid.SetColumn(iconStack, 1);
        titleRow.Children.Add(iconStack);


        if (entry.Format == "markdown")
        {
            iconStack.Children.Add(new Viewbox
            {
                Width = 16, Height = 16,
                Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new PathIcon
                {
                    Data = App.CreateGeometry(IconData.MdBadge),
                    Foreground = new SolidColorBrush(Color.FromArgb(0xFF, 0xFF, 0xD7, 0x00))
                }
            });
        }
        else if (entry.Format == "html")
        {

            iconStack.Children.Add(new Viewbox
            {
                Width = 16, Height = 16,
                Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new PathIcon
                {
                    Data = App.CreateGeometry(IconData.DiaryHtmlTag),
                    Foreground = new SolidColorBrush(Color.FromArgb(0xFF, 0xFF, 0xD7, 0x00))
                }
            });
        }

        var pinIcon = new Viewbox
        {
            Width = 16, Height = 16,
            Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
            Visibility = entry.IsPinned ? Visibility.Visible : Visibility.Collapsed,
            Child = new PathIcon
            {
                Data = App.CreateGeometry(IconData.CardPin),
                Foreground = new SolidColorBrush(PaperTheme.BrandColor)
            }
        };
        iconStack.Children.Add(pinIcon);
        _diaryPinIcons[entry] = pinIcon;

        var starIcon = new Viewbox
        {
            Width = 16, Height = 16,
            Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
            Visibility = entry.IsStarred ? Visibility.Visible : Visibility.Collapsed,
            Child = new PathIcon
            {
                Data = App.CreateGeometry(IconData.CardStar),
                Foreground = new SolidColorBrush(PaperTheme.BrandColor)
            }
        };
        iconStack.Children.Add(starIcon);
        _diaryStarIcons[entry] = starIcon;

        Grid.SetRow(titleRow, 0);
        innerGrid.Children.Add(titleRow);

        var timeRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 6, 0, 0),
            Spacing = 36
        };
        var createdText = string.Format(App.GetString("Diary_Created_At"), entry.CreatedAt.ToString("yyyy-MM-dd HH:mm"));
        var modifiedText = string.Format(App.GetString("Diary_Modified_At"), entry.ModifiedAt.ToString("yyyy-MM-dd HH:mm"));
        timeRow.Children.Add(new TextBlock
        {
            Text = createdText,
            FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.Light,
            CharacterSpacing = App.GetCharacterSpacing(createdText, 60),
            Foreground = App.GetBrush("AppTextTertiaryBrush")
        });
        timeRow.Children.Add(new TextBlock
        {
            Text = modifiedText,
            FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.Light,
            CharacterSpacing = App.GetCharacterSpacing(modifiedText, 60),
            Foreground = App.GetBrush("AppTextTertiaryBrush")
        });

        Grid.SetRow(timeRow, 1);
        innerGrid.Children.Add(timeRow);

        card.Child = innerGrid;

        AttachCardDrag(card);

        return card;
    }

    private void AttachCardHover(Border card)
    {

        var baseColor = Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF);
        if (App.GetBrush("AppBorderBrush") is SolidColorBrush baseBrush)
        {
            baseColor = baseBrush.Color;
            card.BorderBrush = new SolidColorBrush(baseColor);
        }
        var hoverColor = Color.FromArgb(
            (byte)Math.Min(baseColor.A + 0x30, 0xFF),
            baseColor.R,
            baseColor.G,
            baseColor.B);
        card.PointerEntered += (_, _) =>
        {
            if (_dragging) return;


            if (card.BorderBrush is SolidColorBrush sb) sb.Color = hoverColor;
            if (App.IsAnimationsEnabled && App.IsHoverLiftEnabled && card.RenderTransform is TranslateTransform t)
            {
                var la = new DoubleAnimation { To = -3, Duration = TimeSpan.FromMilliseconds(200), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                var st = new Storyboard(); Storyboard.SetTarget(la, t); Storyboard.SetTargetProperty(la, "Y"); st.Children.Add(la); st.Begin();
            }
        };
        card.PointerExited += (_, _) =>
        {
            if (_dragging) return;
            if (card.BorderBrush is SolidColorBrush sb) sb.Color = baseColor;
            if (App.IsAnimationsEnabled && App.IsHoverLiftEnabled && card.RenderTransform is TranslateTransform t)
            {
                var la = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(300), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
                var st = new Storyboard(); Storyboard.SetTarget(la, t); Storyboard.SetTargetProperty(la, "Y"); st.Children.Add(la); st.Begin();
            }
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
            if (_currentFilter != "all") return;
            if (card.Tag is DiaryEntry d && d.IsPinned) return;
            if (App.IsDescendantOfButton(e.OriginalSource as Microsoft.UI.Xaml.DependencyObject)) return;
            var pt = e.GetCurrentPoint(card);
            if (pt.Properties.IsRightButtonPressed || !pt.Properties.IsLeftButtonPressed) return;
            grabOffset = pt.Position;
            var pointer = e.Pointer;
            armed = true;


            var rtb = new RenderTargetBitmap();
            var renderOp = rtb.RenderAsync(card);
            bool renderOk = false;

            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            timer.Tick += async (_, _) =>
            {
                timer.Stop(); timer = null;
                if (!armed || _dragging || !card.IsLoaded) { armed = false; return; }
                try { await renderOp; renderOk = true; } catch { renderOk = false; }
                if (!armed || _dragging || !card.IsLoaded) { armed = false; return; }
                BeginDrag(card, grabOffset, renderOk ? rtb : null);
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

    private void BeginDrag(Border card, Point grabOffset, RenderTargetBitmap? rtb)
    {
        _dragging = true;
        _dragCard = card;
        _grabOffset = grabOffset;
        _dropCache = null; _dropCacheDirty = true;
        _dropIndex = _dragOriginIndex = CountVisibleBefore(card);

        App.StopCardEntrance(card);
        card.BorderBrush = new SolidColorBrush(PaperTheme.BrandColor);
        card.BorderThickness = new Thickness(2);
        card.Opacity = 0.35;
        card.RenderTransform = new TranslateTransform();



        if (rtb == null) { _dragGhost = null; return; }

        try
        {
            var ghost = new Image
            {
                Source = rtb,
                Width = card.ActualWidth,
                Height = card.ActualHeight,
                Opacity = 0.92,
            };
            var pos = card.TransformToVisual(RootGrid).TransformPoint(new Point(0, 0));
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
        var pos = e.GetCurrentPoint(RootGrid).Position;
        _lastPointerInRoot = pos;
        if (_dragGhost != null)
        {
            Canvas.SetLeft(_dragGhost, pos.X - _grabOffset.X);
            Canvas.SetTop(_dragGhost, pos.Y - _grabOffset.Y);
        }
        var ptInList = e.GetCurrentPoint(DiaryList).Position;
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
        foreach (var child in DiaryList.Children)
        {
            if (ReferenceEquals(child, _dropIndicator)) continue;

            if (child is FrameworkElement fe && fe.Visibility == Visibility.Visible)
            {
                var top = fe.TransformToVisual(DiaryList).TransformPoint(new Point(0, 0)).Y;
                _dropCache.Add((fe, top, fe.ActualHeight / 2));
            }
        }
        _dropCacheDirty = false;
    }

    private void UpdateDropIndicator(int index)
    {


        int pinnedVisible = 0;
        foreach (var child in DiaryList.Children)
            if (child is Border b && b.Visibility == Visibility.Visible && b.Tag is DiaryEntry d && d.IsPinned)
                pinnedVisible++;
        index = Math.Max(index, pinnedVisible);

        if (index == _dragOriginIndex || index == _dragOriginIndex + 1)
        {
            if (_dropIndicator != null) { DiaryList.Children.Remove(_dropIndicator); _dropIndicator = null; _dropCacheDirty = true; }
            _dropIndex = _dragOriginIndex;
            return;
        }

        if (_dropIndex == index && _dropIndicator != null) return;
        if (_dropIndicator != null) { DiaryList.Children.Remove(_dropIndicator); _dropCacheDirty = true; }
        _dropIndicator = CreateDropIndicator();
        DiaryList.Children.Insert(PhysicalIndexForVisibleSlot(index), _dropIndicator);
        _dropIndex = index;
        _dropCacheDirty = true;
    }

    private Border CreateDropIndicator()
    {
        var b = new Border { Height = 16, Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)) };
        b.Child = new Border
        {
            Height = 2,
            CornerRadius = new CornerRadius(1),
            Background = new SolidColorBrush(PaperTheme.BrandColor),
            VerticalAlignment = VerticalAlignment.Center,
        };
        return b;
    }

    private void HandleAutoScroll(PointerRoutedEventArgs e)
    {
        var pt = e.GetCurrentPoint(DiaryScrollViewer).Position;
        double topZone = 40, bottomZone = 40;
        int dir = 0;
        if (pt.Y < topZone) dir = -1;
        else if (pt.Y > DiaryScrollViewer.ViewportHeight - bottomZone) dir = 1;

        if (dir == 0) { StopAutoScroll(); return; }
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
        var newOffset = Math.Clamp(DiaryScrollViewer.VerticalOffset + _autoScrollDir * 8, 0, DiaryScrollViewer.ScrollableHeight);
        DiaryScrollViewer.ChangeView(null, newOffset, null, true);

        if (++_autoScrollFrame < 3) return;
        _autoScrollFrame = 0;
        var ptInList = RootGrid.TransformToVisual(DiaryList).TransformPoint(_lastPointerInRoot);
        UpdateDropIndicator(ComputeDropIndex(ptInList));
    }

    private void EndDrag()
    {
        if (!_dragging || _dragCard == null) return;
        var card = _dragCard;
        _dragCard = null;
        _dragging = false;
        _dragEndTime = DateTime.Now;
        _dragEndCard = card;

        int dropIndex = _dropIndex;

        if (_dragGhost != null) { DragLayer.Children.Remove(_dragGhost); _dragGhost = null; }
        if (_dropIndicator != null) { DiaryList.Children.Remove(_dropIndicator); _dropIndicator = null; }
        StopAutoScroll();

        card.BorderBrush = new SolidColorBrush(App.GetBrush("AppBorderBrush").Color);
        card.BorderThickness = new Thickness(1);
        card.Opacity = 1;




        if (!ReferenceEquals(card.Parent, DiaryList)) return;



        int curVisible = CountVisibleBefore(card);
        int dst = dropIndex > curVisible ? dropIndex - 1 : dropIndex;
        if (dst != curVisible)
        {
            DiaryList.Children.Remove(card);
            DiaryList.Children.Insert(PhysicalIndexForVisibleSlot(dst), card);






            PersistDiaryOrder();
        }
    }


    private int CountVisibleBefore(Border card)
    {
        int n = 0;
        foreach (var child in DiaryList.Children)
        {
            if (ReferenceEquals(child, card)) break;
            if (child is FrameworkElement fe && fe.Visibility == Visibility.Visible) n++;
        }
        return n;
    }



    private int PhysicalIndexForVisibleSlot(int visibleSlot)
    {
        int seen = 0;
        for (int i = 0; i < DiaryList.Children.Count; i++)
        {
            if (DiaryList.Children[i] is FrameworkElement fe && fe.Visibility == Visibility.Visible)
            {
                if (seen == visibleSlot) return i;
                seen++;
            }
        }
        return DiaryList.Children.Count;
    }




    private void PersistDiaryOrder()
    {




        if (_loadCts != null) { _persistOrderAfterRender = true; return; }
        int order = 0;
        foreach (var child in DiaryList.Children)
            if (child is Border b && b.Visibility == Visibility.Visible && b.Tag is DiaryEntry d && !d.IsPinned)
                d.Order = ++order;
        foreach (var child in DiaryList.Children)
            if (child is Border b2 && b2.Visibility != Visibility.Visible && b2.Tag is DiaryEntry h && !h.IsPinned)
                h.Order = ++order;
        App.Store?.SaveAsync();
    }

    public bool FlashDiaryById(string id)
    {
        foreach (var child in DiaryList.Children)
        {
            if (child is not Microsoft.UI.Xaml.Controls.Border card || card.Tag is not Models.DiaryEntry entry || entry.Id != id) continue;


            if (card.Visibility != Visibility.Visible && _currentFilter != "all")
            {
                SetFilter("all");


                try { DiaryList.UpdateLayout(); } catch { }
            }
            try
            {
                var t = card.TransformToVisual(DiaryScrollViewer);
                var pt = t.TransformPoint(new Windows.Foundation.Point(0, 0));
                DiaryScrollViewer.ChangeView(null, System.Math.Max(0, DiaryScrollViewer.VerticalOffset + pt.Y - 20), null, false);
            }
            catch { }
            App.FlashCard(card);
            return true;
        }
        return false;
    }

    private void UpdateEmptyHint()
    {
        bool anyVisible = false;
        foreach (var c in DiaryList.Children) if (c.Visibility == Visibility.Visible) { anyVisible = true; break; }
        if (anyVisible) { EmptyHint.Visibility = Visibility.Collapsed; return; }

        var title = !string.IsNullOrEmpty(App.CurrentWorkspaceId) ? App.GetString("Workspace_EmptyHint") : _currentFilter switch
        {
            "diary" => App.GetString("Diary_Filter_Diary_Empty"),
            "document" => App.GetString("Diary_Filter_Document_Empty"),
            _ => App.GetString("Diary_Empty_Tip"),
        };
        EmptyHint.Content = Novara.Services.EmptyHintBuilder.Build(
            Novara.Services.EmptyStateArt.ClickBody, Novara.Services.EmptyStateArt.ClickAccent, 1024, 1024,
            title, App.GetString("Diary_Empty_Sub"));
        EmptyHint.Visibility = Visibility.Visible;
    }


    public string GetFilter() => _currentFilter;
    public void SetFilter(string filter)
    {
        _currentFilter = filter;
        ApplyCardFilters();
    }


    public void ApplyCardFilters()
    {
        string wsId = App.CurrentWorkspaceId;
        bool wsActive = !string.IsNullOrEmpty(wsId);
        foreach (var child in DiaryList.Children)
        {
            if (child is not Border b || b.Tag is not DiaryEntry d) continue;
            bool isDoc = d.Format == "markdown";
            bool typeMatch = _currentFilter == "all" || (_currentFilter == "document" && isDoc) || (_currentFilter == "diary" && !isDoc);
            bool wsMatch = !wsActive || d.WorkspaceId == wsId;
            b.Visibility = (typeMatch && wsMatch) ? Visibility.Visible : Visibility.Collapsed;
        }
        UpdateEmptyHint();
    }





    private MenuFlyout BuildEmptyAreaMenu()
    {
        var menu = new MenuFlyout();
        menu.MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"];


        var newDocItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Diary_New_Document"),
            Icon = new PathIcon { Data = App.CreateGeometry(IconData.Document), Foreground = App.GetBrush("IconForegroundBrush") }
        };
        newDocItem.Click += (_, _) => App.MainWindow?.NavigateToEditor(null, "markdown");
        menu.Items.Add(newDocItem);

        var newDiaryItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Menu_New_Diary"),
            Icon = new PathIcon { Data = App.CreateGeometry(IconData.NewDiary), Foreground = App.GetBrush("IconForegroundBrush") }
        };
        newDiaryItem.Click += (_, _) => App.MainWindow?.NavigateToEditor();
        menu.Items.Add(newDiaryItem);

        var importDocItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Diary_Import_Document"),
            Icon = new PathIcon { Data = App.CreateGeometry(IconData.Import), Foreground = App.GetBrush("IconForegroundBrush") }
        };
        importDocItem.Click += (_, _) => _ = ImportDocument();
        menu.Items.Add(importDocItem);

        return menu;
    }


    private async System.Threading.Tasks.Task ImportDocument()
    {
        try
        {
            var path = FilePicker.PickFile("*.md;*.markdown");
            if (path == null) return;
            await ImportDocumentFromPath(path);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"导入 Markdown 失败: {ex.Message}");
            App.ShowToast(App.GetString("Diary_Import_Fail"), ToastTone.Error);
        }
    }




    public async System.Threading.Tasks.Task ImportDocumentFromPath(string filePath)
    {
        try
        {
            var ext = Path.GetExtension(filePath);
            if (!string.Equals(ext, ".md", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(ext, ".markdown", StringComparison.OrdinalIgnoreCase)) return;

            if (new FileInfo(filePath).Length > 2 * 1024 * 1024) { App.ShowToast(App.GetString("Diary_Import_TooLarge"), ToastTone.Error); return; }


            string content;
            try
            {
                var bytes = await File.ReadAllBytesAsync(filePath);
                content = new System.Text.UTF8Encoding(false, true).GetString(bytes);
                if (content.Length > 0 && content[0] == '\uFEFF') content = content.Substring(1);
            }
            catch (System.Text.DecoderFallbackException)
            {
                App.ShowToast(App.GetString("Diary_Import_Fail"), ToastTone.Error);
                return;
            }


            if (string.IsNullOrWhiteSpace(content))
            {
                App.ShowToast(App.GetString("Diary_Import_Empty"));
                return;
            }


            var title = Path.GetFileNameWithoutExtension(filePath).Trim();

            title = DiaryEditorPage.EnforceTitleLength(title);




            var entry = new DiaryEntry { Title = title, Content = content, Format = "markdown", WorkspaceId = App.CurrentWorkspaceId };
            UpsertDiary(entry);
            SetFilter("all");
            FlashDiaryById(entry.Id);
            App.ShowToast(App.GetString("Common_Toast_Imported"));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"导入 Markdown 失败: {ex.Message}");
            App.ShowToast(App.GetString("Diary_Import_Fail"), ToastTone.Error);
        }
    }


    private void UpdatePinStarMenuItems(DiaryEntry entry)
    {
        if (_cardPinItem != null)
        {
            _cardPinItem.Text = entry.IsPinned ? App.GetString("Menu_Unpin") : App.GetString("Menu_Pin");
            if (_cardPinItem.Icon is PathIcon p) p.Data = App.CreateGeometry(entry.IsPinned ? IconData.Unpin : IconData.Pin);
        }
        if (_cardStarItem != null)
        {
            _cardStarItem.Text = entry.IsStarred ? App.GetString("Menu_Unstar") : App.GetString("Menu_Star");
            if (_cardStarItem.Icon is PathIcon s) s.Data = App.CreateGeometry(entry.IsStarred ? IconData.Unstar : IconData.Star);
        }


        bool isDoc = entry.Format == "markdown";
        if (_cardExportItem != null)
            _cardExportItem.Text = isDoc ? App.GetString("Diary_Export") : App.GetString("Menu_ExportMd");
        if (_cardExportNoImageItem != null)
            _cardExportNoImageItem.Visibility = isDoc ? Visibility.Collapsed : Visibility.Visible;

        if (_cardExportImageItem != null)
            _cardExportImageItem.Visibility = isDoc ? Visibility.Collapsed : Visibility.Visible;
    }

    private MenuFlyout BuildCardContextMenu()
    {
        var menu = new MenuFlyout();
        menu.MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"];

        var pinItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Menu_Pin"),
            Icon = new PathIcon
            {
                Data = (Geometry)Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue(typeof(Geometry), IconData.Pin),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };
        _cardPinItem = pinItem;
        pinItem.Click += (s, _) => { if (_currentMenuTarget != null) TogglePin(_currentMenuTarget); };

        var starItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Menu_Star"),
            Icon = new PathIcon
            {
                Data = (Geometry)Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue(typeof(Geometry), IconData.Star),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };
        _cardStarItem = starItem;
        starItem.Click += (s, _) => { if (_currentMenuTarget != null) ToggleStar(_currentMenuTarget); };

        var exportItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Menu_ExportMd"),
            Icon = new PathIcon
            {
                Data = (Geometry)Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue(typeof(Geometry), IconData.ExportMd),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };
        exportItem.Click += (s, _e) => { if (_currentMenuTarget != null) _ = ExportDiaryAsMarkdown(_currentMenuTarget, false); };
        _cardExportItem = exportItem;

        var exportNoImageItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Menu_ExportMdNoImage"),
            Icon = new PathIcon
            {
                Data = (Geometry)Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue(typeof(Geometry), IconData.ExportMdNoImage),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };
        exportNoImageItem.Click += (s, _e) => { if (_currentMenuTarget != null) _ = ExportDiaryAsMarkdown(_currentMenuTarget, true); };
        _cardExportNoImageItem = exportNoImageItem;

        var exportImageItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Menu_ExportImage"),
            Icon = new PathIcon
            {
                Data = (Geometry)Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue(typeof(Geometry), IconData.ExportImage),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };
        exportImageItem.Click += (s, _e) => { if (_currentMenuTarget != null) _ = ExportDiaryAsImage(_currentMenuTarget); };
        _cardExportImageItem = exportImageItem;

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
        deleteItem.Click += (s, _) => { if (_currentMenuTarget != null) OpenDeleteConfirmDialog(); };

        menu.Items.Add(pinItem);
        menu.Items.Add(starItem);
        menu.Items.Add(exportItem);
        menu.Items.Add(exportNoImageItem);
        menu.Items.Add(exportImageItem);
        menu.Items.Add(sep);
        menu.Items.Add(deleteItem);
        return menu;
    }





    public void UpsertDiary(DiaryEntry entry)
    {



        var all = App.Store?.Database.DiaryItems;
        var existing = all?.Find(d => d.Id == entry.Id);
        if (existing != null)
        {



            if (existing.PurgedAt != default) return;
            existing.Title = entry.Title;
            existing.Content = entry.Content;
            existing.Format = entry.Format;
            existing.ModifiedAt = entry.ModifiedAt;
            if (existing.IsDeleted)
            {
                existing.IsDeleted = false;
                existing.DeletedAt = default;
            }
            if (!_diaries.Contains(existing)) _diaries.Add(existing);
        }
        else
        {
            entry.Id = Guid.NewGuid().ToString(); entry.CreatedAt = DateTime.Now; entry.ModifiedAt = DateTime.Now;



            var wsId = App.CurrentWorkspaceId;
            bool inView(DiaryEntry d) => string.IsNullOrEmpty(wsId) || d.WorkspaceId == wsId;
            if (all != null && all.Any(d => !d.IsDeleted && inView(d) && d.Order > 0))
            {


                foreach (var d in all) if (!d.IsDeleted && !d.IsPinned && inView(d) && d.Order > 0) d.Order++;
                entry.Order = 1;
            }
            App.Store?.Database.DiaryItems.Add(entry); _diaries.Add(entry);
        }
        App.Store?.SaveAsync();
        RefreshDiaryList();
    }

    private void TogglePin(DiaryEntry entry)
    {
        if (!entry.IsPinned)
        {

            foreach (var d in _diaries)
            {

                if (d != entry && d.IsPinned && d.Format == entry.Format && d.WorkspaceId == entry.WorkspaceId)
                {
                    d.IsPinned = false;
                    d.PinnedAt = null;
                    if (_diaryPinIcons.TryGetValue(d, out var opv)) opv.Visibility = Visibility.Collapsed;
                }
            }
            entry.IsPinned = true;
            entry.PinnedAt = DateTime.Now;
        }
        else
        {
            entry.IsPinned = false;
            entry.PinnedAt = null;
        }

        App.Store?.SaveAsync();
        if (_diaryPinIcons.TryGetValue(entry, out var pv))
            pv.Visibility = entry.IsPinned ? Visibility.Visible : Visibility.Collapsed;

        if (entry.IsPinned)
        {


            if (_loadCts != null) RefreshDiaryList();
            else ReorderDiaryCards();
        }
    }

    private void ToggleStar(DiaryEntry entry)
    {
        entry.IsStarred = !entry.IsStarred;
        App.Store?.SaveAsync();
        if (_diaryStarIcons.TryGetValue(entry, out var sv))
            sv.Visibility = entry.IsStarred ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ReorderDiaryCards()
    {
        var ordered = DiaryList.Children.Cast<Border>()
            .OrderByDescending(c => c.Tag is DiaryEntry d && d.IsPinned)
            .ThenByDescending(c => c.Tag is DiaryEntry d && d.IsPinned ? (d.PinnedAt ?? d.ModifiedAt) : DateTime.MinValue)
            .ThenBy(c => c.Tag is DiaryEntry d ? (d.Order <= 0 ? int.MaxValue : d.Order) : int.MaxValue)
            .ThenByDescending(c => c.Tag is DiaryEntry d ? d.ModifiedAt : DateTime.MinValue)
            .ToList();
        for (int i = 0; i < ordered.Count; i++)
        {
            int idx = DiaryList.Children.IndexOf(ordered[i]);
            if (idx != i) DiaryList.Children.Move((uint)idx, (uint)i);
        }
    }

    private void DeleteDiary(DiaryEntry entry)
    {


        Microsoft.UI.Xaml.Controls.Border? card = null;
        foreach (var child in DiaryList.Children)
            if (child is Microsoft.UI.Xaml.Controls.Border b && ReferenceEquals(b.Tag, entry)) { card = b; break; }

        if (card == null || card.Parent != DiaryList)
        {

            _diaries.Remove(entry);
            entry.IsDeleted = true;
            entry.DeletedAt = DateTime.Now;
            entry.IsPinned = false; entry.PinnedAt = null; entry.IsStarred = false;
            App.Store?.SaveAsync();
            _diaryPinIcons.Remove(entry);
            _diaryStarIcons.Remove(entry);
            _currentMenuTarget = null;
            RefreshDiaryList();
            App.ShowToast(App.GetString("Common_Toast_Deleted"));
            return;
        }

        App.PlayCardRemoval(DiaryList, card, _dragging, () =>
        {
            _diaries.Remove(entry);
            entry.IsDeleted = true;
            entry.DeletedAt = DateTime.Now;
            entry.IsPinned = false; entry.PinnedAt = null; entry.IsStarred = false;
            App.Store?.SaveAsync();
            _diaryPinIcons.Remove(entry);
            _diaryStarIcons.Remove(entry);
            _currentMenuTarget = null;
            RefreshDiaryList();
            App.ShowToast(App.GetString("Common_Toast_Deleted"));
        });
    }







    private async System.Threading.Tasks.Task ExportDiaryAsMarkdown(DiaryEntry entry, bool removeImages)
    {
        try
        {
            if (App.MainWindow is null) return;
            var path = FilePicker.PickSaveFile(SanitizeFileName(entry.Title), new[] { ("Markdown", new[] { ".md" }) });
            if (path == null) return;

            string md;
            if (entry.Format == "markdown")
                md = entry.Content;
            else
                md = HtmlToMarkdown(App.DiaryTitleText(entry.Title), entry.Content, removeImages);
            File.WriteAllText(path, md, new UTF8Encoding(false));
            App.ShowToast(App.GetString("Common_Toast_Exported"));
        }
        catch (Exception ex)
        {


            System.Diagnostics.Debug.WriteLine($"导出 Markdown 失败: {ex.Message}");
            Services.CrashLogger.LogNote("DiaryExportMarkdown", ex.Message);
            App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
        }
    }

    private static string SanitizeFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "diary";
        var cleaned = Regex.Replace(name, @"[<>:""/\\|?*]", "_");
        cleaned = cleaned.Trim().TrimEnd('.');
        return string.IsNullOrEmpty(cleaned) ? "diary" : cleaned;
    }









    private async System.Threading.Tasks.Task ExportDiaryAsImage(DiaryEntry entry)
    {
        string? picked = null;
        try
        {
            if (App.MainWindow is null) return;
            var path = picked = FilePicker.PickSaveFile(SanitizeFileName(entry.Title), new[] { ("PNG", new[] { ".png" }) });
            if (path == null) return;

            var logo = ImageExportService.TryReadLogoBrandHtml();
            var exportedAt = DateTime.Now;
            string content = HtmlSanitizer.Sanitize(entry.Content ?? "");
            string title = App.DiaryTitleText(entry.Title);
            string wide = ImageExportTemplates.BuildDiaryHtml(title, content,
                entry.CreatedAt, entry.ModifiedAt, ImageExportTemplates.WideWidth, exportedAt, logo);
            string narrow = ImageExportTemplates.BuildDiaryHtml(title, content,
                entry.CreatedAt, entry.ModifiedAt, ImageExportTemplates.NarrowWidth, exportedAt, logo);

            var narrowPath = ImageExportService.SiblingPath(path, "_mobile");
            int wideParts = 0, narrowParts = 0;
            bool wideDone = false, narrowDone = false;
            var session = await ImageExportSession.BeginAsync(wide, ImageExportTemplates.WideWidth, RootGrid);
            if (session != null)
            {
                try
                {
                    (wideParts, wideDone) = await session.ScreenshotToFileAsync(path);
                    if (wideDone && await session.LoadAsync(narrow, ImageExportTemplates.NarrowWidth))
                        (narrowParts, narrowDone) = await session.ScreenshotToFileAsync(narrowPath);
                }
                finally { session.Close(); }
            }
            if (wideDone && narrowDone)
            {
                int parts = Math.Max(wideParts, narrowParts);
                App.ShowToast(parts > 1
                    ? string.Format(App.GetString("Export_Image_MultiPart"), parts)
                    : App.GetString("Common_Toast_Exported"));
            }
            else
            {
                ImageExportService.DeleteGroupFiles(path, wideParts);
                ImageExportService.DeleteGroupFiles(narrowPath, narrowParts);
                App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
            }
        }
        catch (Exception ex)
        {

            System.Diagnostics.Debug.WriteLine($"导出图片失败: {ex.Message}");
            if (picked != null)
            {
                ImageExportService.DeleteGroupFiles(picked, 0);
                ImageExportService.DeleteGroupFiles(ImageExportService.SiblingPath(picked, "_mobile"), 0);
            }
            App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
        }
    }

    private static string HtmlToMarkdown(string title, string html, bool removeImages = false)
    {
        var sb = new StringBuilder();
        sb.Append("# ").Append(title).AppendLine().AppendLine();

        if (string.IsNullOrWhiteSpace(html)) return sb.ToString();




        var t = html;



        t = Regex.Replace(t, @"<img[^>]*src=[""']([^""']+)[""'][^>]*/?>",
            removeImages ? "" : "![]($1)", RegexOptions.IgnoreCase);


        t = Regex.Replace(t, @"</?(?:b|strong)>", "**", RegexOptions.IgnoreCase);
        t = Regex.Replace(t, @"</?(?:i|em)>", "*", RegexOptions.IgnoreCase);

        t = Regex.Replace(t, @"</?(?:u|font|span|p|div)[^>]*>", "", RegexOptions.IgnoreCase);


        t = Regex.Replace(t, @"<ul[^>]*>", "\n", RegexOptions.IgnoreCase);
        t = Regex.Replace(t, @"</ul>", "\n", RegexOptions.IgnoreCase);
        t = Regex.Replace(t, @"<ol[^>]*>", "\n", RegexOptions.IgnoreCase);
        t = Regex.Replace(t, @"</ol>", "\n", RegexOptions.IgnoreCase);
        t = Regex.Replace(t, @"<li[^>]*>", "- ", RegexOptions.IgnoreCase);
        t = Regex.Replace(t, @"</li>", "\n", RegexOptions.IgnoreCase);


        t = Regex.Replace(t, @"<br\s*/?>", "\n", RegexOptions.IgnoreCase);


        t = Regex.Replace(t, @"<[^>]+>", "");



        t = System.Net.WebUtility.HtmlDecode(t);


        t = Regex.Replace(t, @"\n{3,}", "\n\n");

        sb.Append(t.Trim());
        return sb.ToString();
    }





    private void OpenDeleteConfirmDialog()
    {



        DialogUi.ShowOverlay(RootGrid, _dialogGens, _dialogMap, DeleteConfirmOverlay, DeleteConfirmDialog, DeleteConfirmDialogTransform, _dialogWidthFit);
        DialogDepth.VeilShow();
    }

    private void ReclampVisibleDialogs()
        => DialogUi.ReclampVisibleDialogs(RootGrid, _dialogMap, _dialogScrollFit, _dialogWidthFit);

    private void CloseDeleteConfirmDialog()
    {
        DialogDepth.VeilHide();
        _currentMenuTarget = null;
        DialogUi.HideOverlay(RootGrid, _dialogGens, _dialogMap, DeleteConfirmOverlay, DeleteConfirmDialog, DeleteConfirmDialogTransform, () => { });
    }

    private void DeleteConfirmCloseButton_Click(object sender, RoutedEventArgs e) => CloseDeleteConfirmDialog();
    private void DeleteCancelButton_Click(object sender, RoutedEventArgs e) => CloseDeleteConfirmDialog();

    private void DeleteConfirmScrim_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, DeleteConfirmScrim)) CloseDeleteConfirmDialog();
    }

    private void DeleteConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        if (_currentMenuTarget != null)
        {
            DeleteDiary(_currentMenuTarget);
        }
        CloseDeleteConfirmDialog();
    }

    private void RootGrid_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {

        if (!args.TryGetPosition(RootGrid, out var point)) point = new Windows.Foundation.Point(0, 0);
        App.ShowContextMenuDeferred(RootGrid, point, () => _emptyAreaMenu);
    }
}

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using System;
using System.Collections.Generic;
using System.Linq;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.UI;
using Novara.Models;
using Novara.Services;

namespace Novara.Pages;

public sealed partial class BasicMemoPage : Page
{
    private readonly MenuFlyout _contextMenu;
    private string _pendingMenuAction = null!;

    private string _selectedIcon = "";
    private Services.IconRing? _iconRing;
    private string _entrySelectedIcon = "";
    private Services.IconRing? _entryIconRing;
    private bool _entryIconBuilt;
    private bool _entryDialogVeilShown;
    private readonly System.Random _iconRandom = new();

    private string _selectedEntryType = "";
    private MenuFlyout _entryTypeMenu = null!;

    private Border _currentGroupCard = null!;
    private Border _pinnedGroupCard = null!;
    private Dictionary<Border, FrameworkElement> _pinIcons = new();
    private HashSet<Border> _starredCards = new();
    private Dictionary<Border, FrameworkElement> _starIcons = new();
    private Dictionary<Border, TextBlock> _groupNameTexts = new();

    private readonly Dictionary<Border, (string name, string iconKey)> _groupData = new();

    private readonly Dictionary<Border, Guid> _groupIds = new();
    private readonly Dictionary<Border, Guid> _entryIds = new();
    private readonly Dictionary<Border, DateTime> _groupCreatedAt = new();
    private readonly Dictionary<Border, DateTime> _entryCreatedAt = new();
    private bool _storeLoaded;
    private System.Threading.CancellationTokenSource? _renderCts;
    private Novara.Models.NovaraDatabase? _loadedDb;
    private List<Border> _standaloneEntries = new();
    private HashSet<Border> _entriesInGroup = new();
    private Border _uncategorizedCard = null!;
    private Border _targetGroupCard = null!;
    private Border _currentEntryCard = null!;


    private readonly HashSet<Border> _pinnedEntryCards = new();
    private Border _editingEntryCard = null!;

    private string _editOrigName = "";
    private string _editOrigIcon = "";
    private List<(string label, string value)> _editOrigFields = new();
    private string _editGroupOrigName = "";
    private Border _pendingMoveEntry = null!;


    private readonly Dictionary<Border, int> _pinnedGroupPriorSlots = new();
    private Dictionary<Border, FrameworkElement> _entryPinIcons = new();
    private HashSet<Border> _starredEntries = new();
    private Dictionary<Border, FrameworkElement> _entryStarIcons = new();
    private Dictionary<Border, (string type, string name, string keyInfo, List<(string, string, bool)> fields)> _entryData = new();

    private const string ModelIdFieldLabel = "模型 ID";
    private const string ModelStarFieldLabel = "模型星标";
    private static bool IsHiddenModelField(string label) => label is ModelIdFieldLabel or ModelStarFieldLabel;
    private Border? _modelManageCard;
    private readonly List<string> _modelManageOfficialModels = new();
    private readonly HashSet<string> _modelManageOfficialStars = new(StringComparer.Ordinal);
    private readonly HashSet<string> _modelCustomStars = new(StringComparer.Ordinal);
    private HashSet<string>? _modelCustomStarsSnapshot;
    private List<string>? _modelCustomValuesSnapshot;
    private bool _modelManageFetching;
    private readonly Dictionary<Border, bool> _entryExpand = new();



    private readonly Dictionary<Border, List<TextBlock>> _maskedFieldTexts = new();
    private readonly Dictionary<Border, string> _entryIconKeys = new();

    private readonly Dictionary<TextBox, System.Threading.CancellationTokenSource> _flashCtsMap = new();
    private readonly Dictionary<TextBox, Microsoft.UI.Xaml.Media.Brush> _flashOriginalBgs = new();

    private readonly Dictionary<Border, string> _apiProtocols = new();
    private readonly Dictionary<Border, TextBlock> _groupCountTexts = new();


    private readonly Dictionary<Guid, bool> _groupCollapsed = new();
    private readonly Dictionary<Border, GroupArrow> _groupArrows = new();
    private string _appliedDisplayMode = MemoDisplayMode.Auto;
    private bool _initialLoadCompleted;
    private Border? _pressArmedCard;
    private int _dragGeneration;
    private List<(Border card, bool collapsed)>? _dragGroupFolds;
    private bool? _dragEntryWasExpanded;
    private Border? _apiCheckCard;
    private System.Threading.CancellationTokenSource? _apiCheckCts;
    private string _selectedApiProtocol = "Bearer";
    private Border? _apiDiagCard;
    private System.Threading.CancellationTokenSource? _apiDiagCts;
    private System.Action? _apiConfirmProceed;
    private Border? _apiConfirmCard;
    private readonly List<(string Id, ToggleButton Chip, bool Custom)> _apiConfirmChips = new();
    private int _apiConfirmModelGen;
    private bool _apiConfirmHiding;
    private System.Threading.CancellationTokenSource? _relayProbeCts;
    private Storyboard? _relayProbePulse;
    private Storyboard? _apiCheckPulse;
    private Storyboard? _apiDiagPulse;

    private string _relayProbeUrl = "";
    private string _relayProbeKey = "";
    private string _relayProbeModel = "";


    private bool _relayProbeVeilHeld;

    private int _relayProbeRunningHideGen;
    private int _relayProbeResultHideGen;

    private readonly Dictionary<Grid, Border> _dialogMap = new();
    private readonly DialogUi.DialogWidthFit _dialogWidthFit = new();
    private readonly DialogUi.DialogScrollFit _dialogScrollFit = new();


    private Border? _dragCard;
    private Panel? _dragContainer;
    private bool _dragging;
    private Point _grabOffset;
    private Image? _dragGhost;
    private Border? _dropIndicator;
    private int _dropIndex;
    private List<(FrameworkElement fe, double top, double half)>? _dropCache;
    private bool _dropCacheDirty;
    private int _dragOriginIndex;
    private Point _lastPointerInRoot;
    private int _autoScrollDir;
    private int _autoScrollFrame;
    private bool _autoScrollActive;

    public BasicMemoPage()
    {
        this.InitializeComponent();
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(GenerateBtn2, App.GetString("A11y_Generate"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(GenerateBtn3, App.GetString("A11y_Generate"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(GenerateBtn4, App.GetString("A11y_Generate"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(GenerateBtn5, App.GetString("A11y_Generate"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(GenerateBtn6, App.GetString("A11y_Generate"));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(GenerateBtn7, App.GetString("A11y_Generate"));

        App.ApplyAutomationNames(this);
        Novara.Services.DialogDepth.AttachContainer((Grid)Content);
        MemoRoot.SizeChanged += (_, _) => ReclampVisibleDialogs();
        this.Loaded += Page_Loaded;
        this.Unloaded += OnPageUnloaded;
        this.KeyDown += Page_KeyDown;
        GenerateIcon2.Data = App.CreateGeometry(IconData.Dice);
        GenerateIcon3.Data = App.CreateGeometry(IconData.Dice);
        GenerateIcon4.Data = App.CreateGeometry(IconData.Dice);
        GenerateIcon5.Data = App.CreateGeometry(IconData.Dice);
        GenerateIcon6.Data = App.CreateGeometry(IconData.Dice);
        GenerateIcon7.Data = App.CreateGeometry(IconData.Dice);
        _contextMenu = BuildContextMenu();
        AddInfoIcon.PointerEntered += (_, _) => AddInfoIcon.Opacity = 1.0;
        AddInfoIcon.PointerExited += (_, _) => AddInfoIcon.Opacity = 0.6;



        AttachRelayProbeDisclaimer(RelayProbeResultDisclaimer2Text);
    }


    private void AttachRelayProbeDisclaimer(Microsoft.UI.Xaml.Controls.TextBlock target)
    {
        target.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = App.GetString("Memo_RelayProbe_Disclaimer2") });
        if (!App.CurrentLanguage.StartsWith("zh"))
            target.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = " " });
        var guideLink = new Microsoft.UI.Xaml.Documents.Hyperlink
        {
            Foreground = App.GetBrush("AppPrimaryButtonBrush"),
            UnderlineStyle = Microsoft.UI.Xaml.Documents.UnderlineStyle.None,
        };
        guideLink.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run { Text = App.GetString("Memo_RelayProbe_DatasetGuide") });
        guideLink.Click += RelayProbeDatasetGuide_Click;
        target.Inlines.Add(guideLink);
    }






private MenuFlyout BuildContextMenu()
    {
        var menu = new MenuFlyout();
        menu.MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"];

        var newGroupItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Menu_New_Group"),
            Icon = new PathIcon
            {
                Data = App.CreateGeometry(IconData.NewGroup),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };
        newGroupItem.Click += (s, e) => { _pendingMenuAction = "new_group"; };

        var newEntryItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Menu_New_Entry"),
            Icon = new PathIcon
            {
                Data = App.CreateGeometry(IconData.NewEntry[0] + " " + IconData.NewEntry[1]),
                Foreground = App.GetBrush("IconForegroundBrush")
            }
        };
        newEntryItem.Click += (s, e) => { _pendingMenuAction = "new_entry"; };

        menu.Items.Add(newGroupItem);
        menu.Items.Add(newEntryItem);

        menu.Closed += (s, e) =>
        {
            if (_pendingMenuAction == "new_group")
                OpenNewGroupDialog();
            else if (_pendingMenuAction == "new_entry")
                OpenNewEntryDialog();
            _pendingMenuAction = null!;
        };

        return menu;
    }



    private bool IsLiveGroupCard(Border card)
        => card != null && _groupData.ContainsKey(card) && GroupsContainer.Children.Contains(card);

    private MenuFlyout BuildGroupCardContextMenu(Border card, bool isPinned, bool isStarred)
    {
        var menu = new MenuFlyout();
        menu.MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"];

        var editItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Menu_Edit"),
            Icon = new PathIcon { Data = App.CreateGeometry(IconData.Edit[0] + " " + IconData.Edit[1]), Foreground = App.GetBrush("IconForegroundBrush") }
        };


        editItem.Click += (s, e) => { menu.Hide(); DispatcherQueue.TryEnqueue(() => { if (!IsLiveGroupCard(card)) return; _currentGroupCard = card; OpenEditGroupDialog(); }); };

        var newEntryItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Menu_New_Entry"),
            Icon = new PathIcon { Data = App.CreateGeometry(IconData.NewEntry[0] + " " + IconData.NewEntry[1]), Foreground = App.GetBrush("IconForegroundBrush") }
        };


        newEntryItem.Click += (s, e) => { menu.Hide(); DispatcherQueue.TryEnqueue(() => { if (!IsLiveGroupCard(card)) return; _targetGroupCard = card; OpenNewEntryDialog(keepTargetGroup: true); }); };

        var pinItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = isPinned ? App.GetString("Menu_Unpin") : App.GetString("Menu_Pin"),
            Icon = new PathIcon { Data = App.CreateGeometry(isPinned ? IconData.Unpin : IconData.Pin), Foreground = App.GetBrush("IconForegroundBrush") }
        };
        pinItem.Click += (s, e) => { if (!IsLiveGroupCard(card)) return; if (isPinned) UnpinGroupCard(card); else PinGroupCard(card); };

        var starItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = isStarred ? App.GetString("Menu_Unstar") : App.GetString("Menu_Star"),
            Icon = new PathIcon { Data = App.CreateGeometry(isStarred ? IconData.Unstar : IconData.Star), Foreground = App.GetBrush("IconForegroundBrush") }
        };
        starItem.Click += (s, e) => { if (!IsLiveGroupCard(card)) return; if (isStarred) UnstarGroupCard(card); else StarGroupCard(card); };

        var separator = new MenuFlyoutSeparator();

        var deleteItem = new MenuFlyoutItem
        {
            Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
            Text = App.GetString("Menu_Delete"),
            Foreground = App.GetBrush("AppDangerTextBrush"),
            Icon = new PathIcon { Data = App.CreateGeometry(IconData.SoftDelete), Foreground = App.GetBrush("AppDangerTextBrush") }
        };

        deleteItem.Click += (s, e) => { menu.Hide(); DispatcherQueue.TryEnqueue(() => { if (!IsLiveGroupCard(card)) return; _currentGroupCard = card; OpenDeleteConfirmDialog(isGroup: true); }); };

        menu.Items.Add(pinItem);
        menu.Items.Add(starItem);
        menu.Items.Add(newEntryItem);
        menu.Items.Add(editItem);
        menu.Items.Add(separator);
        menu.Items.Add(deleteItem);

        return menu;
    }

    private MenuFlyout BuildEntryTypeMenu()
    {
        var menu = new MenuFlyout();
        menu.MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"];

        for (int i = 0; i < EntryTypeLabels.Count; i++)
        {
            var type = EntryTypeLabels[i];
            var item = new MenuFlyoutItem
            {
                Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
                Text = TypeLabel(type),
                Icon = new PathIcon { Data = App.CreateGeometry(type switch { "邮箱" => IconData.Email, "账户" => IconData.Account[0] + " " + IconData.Account[1], "API Key" => "M640.45 480.574c17.496 0 31.713 14.041 31.996 31.47l0.004 0.53V811.05c0 88.338-71.612 159.95-159.95 159.95-87.454 0-158.516-70.187-159.929-157.305l-0.021-2.645v-43.29c0-17.673 14.327-32 32-32 17.496 0 31.713 14.042 31.996 31.47l0.004 0.53v43.29c0 52.991 42.958 95.95 95.95 95.95 52.462 0 95.09-42.104 95.937-94.364l0.013-1.586V512.574c0-17.674 14.327-32 32-32zM256.357 352.55c17.673 0 32 14.327 32 32 0 17.496-14.042 31.713-31.47 31.995l-0.53 0.005h-42.745c-52.786 0-95.612 42.94-95.612 95.95 0 52.48 41.974 95.09 94.031 95.938l1.581 0.012H512.5c17.673 0 32 14.327 32 32 0 17.497-14.042 31.714-31.47 31.996l-0.53 0.004H213.612c-88.17 0-159.612-71.63-159.612-159.95 0-87.436 70.02-158.516 156.972-159.929l2.64-0.021h42.745z m554.454 0C899.268 352.55 971 424.15 971 512.5c0 87.468-70.305 158.517-157.54 159.929l-2.649 0.021h-40.997c-17.673 0-32-14.327-32-32 0-17.496 14.042-31.713 31.47-31.995l0.53-0.005h40.997c53.137 0 96.189-42.971 96.189-95.95 0-52.449-42.195-95.09-94.598-95.937l-1.59-0.013H512.5c-17.673 0-32-14.327-32-32 0-17.497 14.042-31.713 31.47-31.996l0.53-0.004h298.311zM512.5 54c87.454 0 158.516 70.187 159.929 157.305l0.021 2.645v42.772c0 17.673-14.327 32-32 32-17.496 0-31.713-14.042-31.996-31.47l-0.004-0.53V213.95c0-52.992-42.958-95.95-95.95-95.95-52.462 0-95.09 42.104-95.937 94.364l-0.013 1.586v297.212c0 17.673-14.327 32-32 32-17.496 0-31.713-14.042-31.996-31.471l-0.004-0.53v-297.21C352.55 125.611 424.162 54 512.5 54z", "网站" => IconData.Website, "银行卡" => IconData.BankCard, "WiFi" => string.Join(" ", IconData.WiFi), "证件" => string.Join(" ", IconData.IdCard), _ => IconData.Custom }), Foreground = App.GetBrush("IconForegroundBrush") }
            };
            item.Click += (s, e) =>
            {
                var prevType = _selectedEntryType;
                try
                {
                    _selectedEntryType = type;
                    EntryTypeButtonText.Text = TypeLabel(type);
                    EntryTypeButtonText.Foreground = App.GetBrush("AppTextPrimaryBrush");
                    ApplyEntryFormLayoutWithRetry(type);
                }
                catch (Exception ex)
                {

                    CrashLogger.LogNote("MemoTypeSwitch", ex.Message);
                    App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
                    if (!string.IsNullOrEmpty(prevType) && prevType != type)
                    {
                        _selectedEntryType = prevType;
                        EntryTypeButtonText.Text = TypeLabel(prevType);
                        try { ApplyEntryFormLayoutWithRetry(prevType); } catch { }
                    }
                }
            };
            menu.Items.Add(item);
        }
        return menu;
    }


    private int PinnedFirstInsertIndex(Panel container, Border incoming)
    {
        var pinned = RegionPinnedEntryCard(container);
        return (pinned != null && !ReferenceEquals(pinned, incoming))
            ? container.Children.IndexOf(pinned) + 1
            : 0;
    }



    private Border? RegionPinnedEntryCard(Panel container)
        => container.Children.OfType<Border>().FirstOrDefault(b => _pinnedEntryCards.Contains(b));



    private void StripEntryPersonalMarks(Border card)
    {
        bool hadPin = _pinnedEntryCards.Remove(card);
        bool hadStar = _starredEntries.Remove(card);
        if (hadPin && _entryPinIcons.ContainsKey(card)) _entryPinIcons[card].Visibility = Visibility.Collapsed;
        if (hadStar && _entryStarIcons.ContainsKey(card)) _entryStarIcons[card].Visibility = Visibility.Collapsed;
        if ((hadPin || hadStar) && _entryIds.TryGetValue(card, out var id))
        {
            var me = FindEntry(id);
            if (me != null) { me.IsPinned = false; me.IsStarred = false; }
        }
    }


    private void MoveEntryToGroup(Border card, Border gb)
    {

        var srcPanel = card.Parent as Panel;
        var srcGroup = OwningGroupCardByParent(card);
        if (srcPanel != null) srcPanel.Children.Remove(card);
        StripEntryPersonalMarks(card);

        if (srcGroup != null && !ReferenceEquals(srcGroup, gb))
        {
            UpdateGroupCount(srcGroup);
            if (EntryStackOf(srcGroup) is { Children.Count: 0 } && EmptyHintOf(srcGroup) is { } eh)
                eh.Visibility = Visibility.Visible;
        }
        _standaloneEntries.Remove(card);
        _entriesInGroup.Add(card);

        if (_entryIds.TryGetValue(card, out var inId) && _groupIds.TryGetValue(gb, out var tGid))
        { var me = FindEntry(inId); if (me != null) me.GroupId = tGid; }
        if (EntryStackOf(gb) is { } entryStack)
        {
            entryStack.Children.Insert(PinnedFirstInsertIndex(entryStack, card), card);
            if (EmptyHintOf(gb) is { } emptyHint)
                emptyHint.Visibility = Visibility.Collapsed;
            UpdateGroupCount(gb);
            SetGroupCollapsed(gb, false, animate: IsLoaded);
        }
        SyncUncategorizedCard();
        PersistAll();
        ApplyCardFilters();
    }


    private Border? FindOwningGroupCard(Border entryCard)
    {
        if (!_entriesInGroup.Contains(entryCard)) return null;
        for (var p = entryCard.Parent as FrameworkElement; p != null; p = p.Parent as FrameworkElement)
            if (p is Border b && _groupNameTexts.ContainsKey(b)) return b;
        return null;
    }



    private Border? OwningGroupCardByParent(Border entryCard)
    {
        for (var p = entryCard.Parent as FrameworkElement; p != null; p = p.Parent as FrameworkElement)
            if (p is Border b && _groupNameTexts.ContainsKey(b)) return b;
        return null;
    }


    private void MoveEntryOut(Border card)
    {
        var p = card.Parent as Panel;
        var srcGroup = OwningGroupCardByParent(card);
        if (p != null) p.Children.Remove(card);
        StripEntryPersonalMarks(card);

        if (srcGroup != null)
        {
            UpdateGroupCount(srcGroup);
            if (EntryStackOf(srcGroup) is { Children.Count: 0 } && EmptyHintOf(srcGroup) is { } eh)
                eh.Visibility = Visibility.Visible;
        }
        _entriesInGroup.Remove(card);



        int insIdx = 0;
        if (_pinnedGroupCard != null && GroupsContainer.Children.Contains(_pinnedGroupCard))
            insIdx = GroupsContainer.Children.IndexOf(_pinnedGroupCard) + 1;

        if (RegionPinnedEntryCard(GroupsContainer) is Border topPinned)
        {
            int pe = GroupsContainer.Children.IndexOf(topPinned) + 1;
            if (pe > insIdx) insIdx = pe;
        }
        if (_uncategorizedCard != null && GroupsContainer.Children.Contains(_uncategorizedCard))
        {
            int uc = GroupsContainer.Children.IndexOf(_uncategorizedCard);
            if (insIdx > uc) insIdx = uc;
        }
        GroupsContainer.Children.Insert(insIdx, card);
        _standaloneEntries.Insert(0, card);

        if (_entryIds.TryGetValue(card, out var outId)) { var me = FindEntry(outId); if (me != null) me.GroupId = null; }
        SyncUncategorizedCard();
        if (_uncategorizedCard != null) SetGroupCollapsed(_uncategorizedCard, false, animate: IsLoaded);
        PersistAll();
        ApplyCardFilters();
    }

    private void EntryTypeButton_Click(object sender, RoutedEventArgs e)
    {
        _entryTypeMenu ??= BuildEntryTypeMenu();
        if (sender is Button btn)
            _entryTypeMenu.ShowAt(btn, new Point(0, btn.ActualHeight + 4));
    }

    private void ResetEntryTypeForms()
    {
        _selectedEntryType = "";
        EntryTypeButtonText.Text = App.GetString("Memo_Entry_TypePlaceholder");
        EntryTypeButtonText.Foreground = App.GetBrush("AppTextTertiaryBrush");
        EntryTypeFormsContainer.Visibility = Visibility.Collapsed;
        EntryNameTextBox.Text = "";
        FormField2TextBox.Text = "";
        FormField3TextBox.Text = "";
        FormField4TextBox.Text = "";
        FormField5TextBox.Text = "";
        FormField6TextBox.Text = "";
        FormField7TextBox.Text = "";
        TotpTextBox.Text = ""; TotpStatus.Text = ""; TotpStatus.Visibility = Visibility.Collapsed;
        TotpSection.Visibility = Visibility.Collapsed;
        CustomFormContainer.Visibility = Visibility.Collapsed;
        CustomNameTextBox.Text = "";
        CustomInfoTextBox_0.Text = "";
        CustomInfoDynamicPanel.Children.Clear();
        _customInfoCount = 1;
        CustomInfoAddButton.Visibility = Visibility.Visible;
        ClearEntryIconSelection();
        UpdateNewEntryConfirmState();
    }



    private void UpdateNewEntryConfirmState()
    {
        string type = _selectedEntryType;
        bool valid = false;
        if (type == "自定义")
        {

            bool hasPreservedTotp = _editingEntryCard != null && _editOrigFields.Any(f => f.Item1 == "TOTP");
            valid = !string.IsNullOrWhiteSpace(CustomNameTextBox.Text)
                 && (!string.IsNullOrWhiteSpace(CustomInfoTextBox_0.Text) || hasPreservedTotp);
        }
        else if (!string.IsNullOrWhiteSpace(type))
        {
            valid = !string.IsNullOrWhiteSpace(EntryNameTextBox.Text);
            if (type == "API Key") valid = valid && !string.IsNullOrWhiteSpace(FormField2TextBox.Text) && !string.IsNullOrWhiteSpace(FormField3TextBox.Text);
            else if (type == "网站") valid = valid && !string.IsNullOrWhiteSpace(FormField2TextBox.Text);
            else if (type == "邮箱" || type == "账户") valid = valid && !string.IsNullOrWhiteSpace(FormField2TextBox.Text);
            else if (type == "银行卡") valid = valid && !string.IsNullOrWhiteSpace(FormField2TextBox.Text);
            else if (type == "WiFi") valid = valid && !string.IsNullOrWhiteSpace(FormField2TextBox.Text);
            else if (type == "证件") valid = valid && !string.IsNullOrWhiteSpace(FormField2TextBox.Text);
        }

        if (valid && _editingEntryCard != null && !EntryContentChanged(type))
            valid = false;
        NewEntryConfirmButton.IsEnabled = valid;
    }

    private void EntryField_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateNewEntryConfirmState();
    }

    private bool _entrancePlayed;
    private bool _confirming;
    private bool _renderInProgress;
    private bool _persistAfterRender;

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {

        LoadFromStore();



        try
        {
            ApplyEntryFormLayoutWithRetry("邮箱");
            ResetEntryTypeForms();
            EntryTypeSection.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex) { CrashLogger.LogException("MemoPrewarm", ex); }



        if (_totpTimer != null && !_totpTimer.IsRunning) _totpTimer.Start();

        EditGroupClosePathIcon.Data = (Geometry)Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue(typeof(Geometry), IconData.Close);
    }


    public void StealFocus() => FocusSink.Focus(FocusState.Programmatic);


    private async void LoadFromStore()
    {
        if (_storeLoaded) return;
        _loadedDb = App.Store?.Database;
        _storeLoaded = true;
        HintText.Visibility = Visibility.Collapsed;
        var db = App.Store?.Database;



        if (db == null) { _storeLoaded = false; return; }

        var groups = db.MemoGroups.ToList();
        var entries = db.MemoEntries.Where(x => !x.IsDeleted).ToList();




        _appliedDisplayMode = MemoDisplayMode.Normalize(db.AppSettings.MemoCardDisplayMode);
        _totpRows.Clear();

        bool playEntrance = !_entrancePlayed;
        int entIdx = 0;



        foreach (var g in groups)
        {
            var card = CreateGroupCard(g.Name, g.IconKey);
            _groupIds[card] = g.Id;
            _groupCreatedAt[card] = g.CreatedAt;
            InitializeGroupCollapsed(card, expandNew: false);
            if (g.IsStarred) { _starredCards.Add(card); if (_starIcons.TryGetValue(card, out var si)) si.Visibility = Visibility.Visible; }
            if (g.IsPinned && _pinnedGroupCard == null) { _pinnedGroupCard = card; if (_pinIcons.TryGetValue(card, out var pi)) pi.Visibility = Visibility.Visible; }



            else if (g.IsPinned) g.IsPinned = false;
            GroupsContainer.Children.Add(card);
            if (playEntrance && entIdx < 10) App.PlayCardEntrance(card, entIdx); entIdx++;
        }


        if (_pinnedGroupCard != null && GroupsContainer.Children.Count > 0 && !ReferenceEquals(GroupsContainer.Children[0], _pinnedGroupCard))
        {
            GroupsContainer.Children.Remove(_pinnedGroupCard);
            GroupsContainer.Children.Insert(0, _pinnedGroupCard);
        }



        bool hasGroups = groups.Count > 0;
        bool anyStandalone = false;
        if (hasGroups)
        {
            var groupIds = _groupIds.Values.ToHashSet();
            anyStandalone = entries.Any(en => en.GroupId is not Guid gid || !groupIds.Contains(gid));
        }
        if (hasGroups && anyStandalone)
        {
            _uncategorizedCard = CreateUncategorizedCard();
            _uncategorizedCard.Visibility = Visibility.Collapsed;
            GroupsContainer.Children.Add(_uncategorizedCard);
            InitializeGroupCollapsed(_uncategorizedCard, expandNew: false);
        }
        bool uncategorizedEntrancePlayed = false;





        var renderEntries = entries;
        if (hasGroups && anyStandalone)
        {
            var renderGroupIds = _groupIds.Values.ToHashSet();
            bool IsUncategorized(MemoEntry en) => en.GroupId is not Guid rgid || !renderGroupIds.Contains(rgid);
            if (entries.Any(en => !IsUncategorized(en)))
            {
                var ordered = new List<MemoEntry>(entries.Count);
                ordered.AddRange(entries.Where(IsUncategorized));
                ordered.AddRange(entries.Where(en => !IsUncategorized(en)));
                renderEntries = ordered;
            }
        }


        _renderInProgress = true;

        _renderCts?.Cancel();
        var renderCts = _renderCts = new System.Threading.CancellationTokenSource();
        try
        {
            await ChunkedRender.RunAsync(renderEntries.Count, 6, DispatcherQueue, (s, e) =>
            {

            var renderWorkspaceId = App.CurrentWorkspaceId;
            bool renderWorkspaceActive = !string.IsNullOrEmpty(renderWorkspaceId);
            for (int i = s; i < e; i++)
            {
                var en = renderEntries[i];
                var fields = en.Fields.Select(f => (f.Label, f.Value, f.CanCopy || f.Label == "备注")).ToList();
                var card = CreateEntryCard(en.Type, en.Name, en.KeyInfo, fields, en.IconKey);
                bool entryInWorkspace = !renderWorkspaceActive
                    || string.Equals(en.WorkspaceId ?? "", renderWorkspaceId, StringComparison.Ordinal);
                if (!entryInWorkspace) card.Visibility = Visibility.Collapsed;
                _entryIds[card] = en.Id;
                _entryIconKeys[card] = en.IconKey;
                _entryCreatedAt[card] = en.CreatedAt;
                if (!string.IsNullOrEmpty(en.Protocol)) _apiProtocols[card] = en.Protocol;
                if (en.IsStarred) { _starredEntries.Add(card); if (_entryStarIcons.TryGetValue(card, out var si)) si.Visibility = Visibility.Visible; }

                if (en.IsPinned) { _pinnedEntryCards.Add(card); if (_entryPinIcons.TryGetValue(card, out var pi)) pi.Visibility = Visibility.Visible; }

                if (en.GroupId is Guid gid)
                {
                    Border? groupCard = null;
                    foreach (var kv in _groupIds)
                        if (kv.Value == gid) { groupCard = kv.Key; break; }
                    if (groupCard != null && EntryStackOf(groupCard) is { } sp)
                    {
                        if (en.IsPinned) sp.Children.Insert(0, card); else sp.Children.Add(card);
                        if (EmptyHintOf(groupCard) is { } eh) eh.Visibility = Visibility.Collapsed;
                        _entriesInGroup.Add(card);
                        UpdateGroupCount(groupCard);
                        continue;
                    }

                }
                if (_uncategorizedCard != null && EntryStackOf(_uncategorizedCard) is { } uStack)
                {


                    if (en.IsPinned) uStack.Children.Insert(0, card); else uStack.Children.Add(card);
                    if (EmptyHintOf(_uncategorizedCard) is { } ueh) ueh.Visibility = Visibility.Collapsed;
                    UpdateGroupCount(_uncategorizedCard);
                    if (!uncategorizedEntrancePlayed && entryInWorkspace)
                    {
                        uncategorizedEntrancePlayed = true;
                        _uncategorizedCard.Visibility = Visibility.Visible;
                        if (playEntrance) App.PlayCardEntrance(_uncategorizedCard, Math.Min(entIdx, 9));
                        entIdx++;
                    }
                    continue;
                }
                if (en.IsPinned)
                {



                    var insIdx = (_pinnedGroupCard != null && GroupsContainer.Children.Count > 0 && ReferenceEquals(GroupsContainer.Children[0], _pinnedGroupCard)) ? 1 : 0;
                    GroupsContainer.Children.Insert(insIdx, card);
                    _standaloneEntries.Insert(0, card);
                }
                else { _standaloneEntries.Add(card); GroupsContainer.Children.Add(card); }
                if (playEntrance && entIdx < 10) App.PlayCardEntrance(card, entIdx); entIdx++;
            }
            }, renderCts.Token);
        }
        catch (System.OperationCanceledException) { return; }
        catch (Exception ex)
        {





            System.Diagnostics.Debug.WriteLine($"备忘录列表渲染失败（页面将被重建）: {ex}");
            App.MainWindow?.RetireTabPage(typeof(BasicMemoPage));
            return;
        }




        finally
        {
            renderCts.Dispose();
            if (ReferenceEquals(_renderCts, renderCts)) { _renderCts = null; _renderInProgress = false; }
        }

        _entrancePlayed = true;



        NormalizePinnedEntriesPerRegion();
        UpdateHintVisibility();


        _initialLoadCompleted = true;
        ApplyMemoDisplayMode(_appliedDisplayMode, animate: false);
        ApplyCardFilters();
        if (_persistAfterRender) { _persistAfterRender = false; PersistAll(); }
    }



    private void NormalizePinnedEntriesPerRegion()
    {
        var db = App.Store?.Database;
        if (db == null) return;
        void Normalize(IEnumerable<Border> cards)
        {
            Border? kept = null;
            foreach (var card in cards)
            {
                if (!_pinnedEntryCards.Contains(card)) continue;
                if (kept is null) { kept = card; continue; }
                _pinnedEntryCards.Remove(card);
                if (_entryPinIcons.TryGetValue(card, out var icon)) icon.Visibility = Visibility.Collapsed;
                if (_entryIds.TryGetValue(card, out var id))
                {
                    var entity = db.MemoEntries.FirstOrDefault(x => x.Id == id);
                    if (entity != null) entity.IsPinned = false;
                }
            }
        }
        Normalize(GroupsContainer.Children.OfType<Border>().Where(b => _entryIds.ContainsKey(b)).ToList());
        foreach (var group in GroupsContainer.Children.OfType<Border>())
            if (EntryStackOf(group) is { } stack)
                Normalize(stack.Children.OfType<Border>().ToList());
        if (_uncategorizedCard != null && EntryStackOf(_uncategorizedCard) is { } ustack)
            Normalize(ustack.Children.OfType<Border>().ToList());
    }


    internal async void ScrollToMain()
    {
        await Services.SmoothScroller.ScrollToTopAsync(MemoScrollViewer);
    }

    private void PersistAll()
    {
        if (_renderInProgress) { _persistAfterRender = true; return; }
        if (_loadedDb != null && !ReferenceEquals(_loadedDb, App.Store?.Database)) return;
        var db = App.Store?.Database;
        if (db == null) return;
        var softDeleted = db.MemoEntries.Where(x => x.IsDeleted).ToList();
        var groupById = db.MemoGroups.ToDictionary(x => x.Id);
        var entryById = db.MemoEntries.ToDictionary(x => x.Id);
        var groups = new List<MemoGroup>();
        var entries = new List<MemoEntry>();

        void CollectEntries(Panel panel)
        {
            foreach (var child in panel.Children)
                if (child is Border eb && _entryIds.TryGetValue(eb, out var eid) && entryById.TryGetValue(eid, out var en))
                    entries.Add(en);
        }

        foreach (var child in GroupsContainer.Children)
        {
            if (child is Border b && _groupIds.TryGetValue(b, out var gid) && groupById.TryGetValue(gid, out var g))
            {
                groups.Add(g);
                if (EntryStackOf(b) is { } sp)
                    CollectEntries(sp);
            }
            else if (child is Border eb && _entryIds.TryGetValue(eb, out var eid) && entryById.TryGetValue(eid, out var en))
            {
                entries.Add(en);
            }
            else if (child == _uncategorizedCard && _uncategorizedCard != null && EntryStackOf(_uncategorizedCard) is { } cp)
            {
                CollectEntries(cp);
            }
        }
        db.MemoGroups.Clear();
        db.MemoGroups.AddRange(groups);



        var groupKnownIds = groups.Select(x => x.Id).ToHashSet();
        var groupOrphans = groupById.Values.Where(x => !groupKnownIds.Contains(x.Id)).ToList();
        db.MemoGroups.AddRange(groupOrphans);




        var memoKnownIds = entries.Select(x => x.Id).Concat(softDeleted.Select(x => x.Id)).ToHashSet();
        var memoOrphans = entryById.Values.Where(x => !x.IsDeleted && !memoKnownIds.Contains(x.Id)).ToList();
        db.MemoEntries.Clear();
        db.MemoEntries.AddRange(entries);


        var memoSeen = entries.Select(x => x.Id).ToHashSet();
        db.MemoEntries.AddRange(softDeleted.Where(x => !memoSeen.Contains(x.Id)));
        db.MemoEntries.AddRange(memoOrphans);
        App.Store?.SaveAsync();
    }

    private MemoEntry? FindEntry(Guid id)
        => App.Store?.Database.MemoEntries.FirstOrDefault(x => x.Id == id);

    private MemoGroup? FindGroup(Guid id)
        => App.Store?.Database.MemoGroups.FirstOrDefault(x => x.Id == id);

    private void ContentGrid_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
    {
        var pos = args.TryGetPosition(sender, out var point) ? point : new Point(0, 0);
        App.ShowContextMenuDeferred((FrameworkElement)sender, pos, () => _contextMenu);
    }

    private void OpenNewGroupDialog(bool keepPendingMove = false)
    {

        if (!keepPendingMove) _pendingMoveEntry = null!;
        DialogHideAnimation.Stop();
        NewGroupDialogTransform.ScaleX = 0.94; NewGroupDialogTransform.ScaleY = 0.94; NewGroupDialogTransform.TranslateY = 24;
        NewGroupDialog.Opacity = 0; DialogScrim.Opacity = 0;
        NewGroupDialogOverlay.Visibility = Visibility.Visible; DialogUi.RegisterDialogClamp(MemoRoot, _dialogMap, NewGroupDialogOverlay, NewGroupDialog, _dialogWidthFit);

        _dialogScrollFit.Fit(UngroupedEntriesScroll, 320, MemoRoot.ActualHeight);
        DialogDepth.VeilShow();
        DialogShowAnimation.Begin();
        _confirming = false;


        try
        {
            InitializeIcons();
        }
        catch (Exception ex)
        {

            _selectedIcon = "";
            _iconRing?.Highlight(null);
            CrashLogger.LogNote("MemoNewGroupDialog", ex.Message);
            App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
        }
        try
        {
            LoadUngroupedEntries();
        }
        catch (Exception ex)
        {

            UngroupedEntriesPanel.Children.Clear();
            UngroupedListSection.Visibility = Visibility.Collapsed;
            CrashLogger.LogNote("MemoNewGroupDialog", ex.Message);
            App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
        }



        GroupNameTextBox.Text = string.Empty;
        ConfirmButton.IsEnabled = false;
    }

    private void GroupNameTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        ConfirmButton.IsEnabled = !string.IsNullOrWhiteSpace(GroupNameTextBox.Text);
    }

    private void CloseNewGroupDialog()
    {
        DialogHideAnimation.Completed -= OnDialogHideCompleted;
        DialogHideAnimation.Completed += OnDialogHideCompleted;
        DialogDepth.VeilHide();
        DialogHideAnimation.Begin();
    }

    private void OnDialogHideCompleted(object? sender, object e)
    {
        DialogHideAnimation.Completed -= OnDialogHideCompleted;
        NewGroupDialogOverlay.Visibility = Visibility.Collapsed;
        _pendingMoveEntry = null!;
    }

    private void CloseDialogButton_Click(object sender, RoutedEventArgs e) => CloseNewGroupDialog();

    private void DialogScrim_Tapped(object sender, TappedRoutedEventArgs e) { if (ReferenceEquals(e.OriginalSource, DialogScrim)) CloseNewGroupDialog(); }

    private void InitializeIcons()
    {
        var iconFiles = new List<string>
        {
            "Group42.png",
            "Group43.png",
            "Group44.png",
            "Group45.png",
            "Group46.png",
            "Group47.png",
            "Group48.png",
            "Group49.png",
            "Group50.png",
            "Group51.png",
            "Group52.png",
            "Group53.png",
            "Group54.png",
            "Group55.png",
            "Group56.png",
            "Group57.png",
            "Group58.png",
            "Group59.png",
            "Group60.png",
            "Group61.png",
            "Group62.png",
            "Group63.png",
            "Group64.png",
            "Group65.png",
            "Group66.png",
            "Group67.png",
            "Group68.png",
            "Group69.png",
            "Group70.png",
            "Group71.png",
            "Group72.png",
            "Group73.png",
            "Group74.png",
            "Group75.png",
            "Group76.png",
            "Group77.png",
            "Group78.png",
            "Group79.png",
            "Group80.png",
            "Group81.png",
            "Group82.png",
            "Group83.png",
            "Group84.png",
            "Group85.png",
            "Group86.png",
            "Group87.png",
            "Group88.png",
            "Group89.png",
            "Group90.png",
            "Group91.png",
            "Group92.png",
            "Group93.png",
            "Group94.png",
            "Group95.png",
            "Group96.png",
            "Group97.png",
            "Group98.png",
            "Group99.png",
            "Group100.png",
            "API 接口_api.png", "VIP_vip.png", "钞票_paper-money.png", "磁带_tape.png",
            "大象_elephant.png", "点击_click.png", "电脑.png", "调色盘_platte.png",
            "发送_send.png", "复制链接.png", "沟通_communication.png", "购物车_shopping.png",
            "广告_ad.png", "广告产品_ad-product.png", "护照_passport-one.png",
            "金融_finance.png", "开心_emotion-happy.png", "两个椭圆_two-ellipses.png",
            "菱形3_diamond-three.png", "魔比斯环_cross-ring-two.png", "钱包_wallet-two.png",
            "趋势_trend.png", "三角形_triangle.png", "生气_angry-face.png",
            "生肖鼠_mouse-zodiac.png", "生肖猪_pig-zodiac.png", "实验_experiment-one.png",
            "世界_world.png", "水费_water-rate.png", "图片1_pic-one.png",
            "图形设计_graphic-design.png", "信息_message.png", "演出_performance.png",
            "衣架_coat-hanger.png", "银行卡_bank-card.png", "应用.png",
            "鹰_eagle.png", "邮件.png", "圆形_round.png", "云端.png",
            "提醒_reminder.png"
        };

        _iconRing ??= new Services.IconRing(IconScrollViewer, IconPanel);
        _iconRing.Tapped -= GroupIconRingTapped;
        _iconRing.Tapped += GroupIconRingTapped;
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                _iconRing.Build(iconFiles.Select(f => System.IO.Path.GetFileNameWithoutExtension(f) ?? string.Empty), tag => new Border
                {
                    Width = 48, Height = 48, CornerRadius = new CornerRadius(12),
                    Background = App.GetBrush("AppSurfaceOverlayBrush"),
                    Tag = tag,
                    Child = IconData.GroupIconMap.TryGetValue(tag, out var key)
                        ? new Viewbox { Width = 24, Height = 24, Stretch = Stretch.Uniform, Child = new PathIcon { Data = App.CreateGeometry(IconData.GetGroupPath(key)), Foreground = App.GetBrush("IconForegroundBrush"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }
                        : null
                });
                break;
            }
            catch (Exception)
            {

                IconPanel.Children.Clear();
                if (attempt >= 2) throw;
            }
        }
        _selectedIcon = "";
        _iconRing?.Highlight(null);
    }

    private void GroupIconRingTapped(Border border)
    {
        _selectedIcon = border.Tag?.ToString() ?? "";
        _iconRing?.Highlight(_selectedIcon);
        _iconRing?.CenterTo(border);
    }





    private void LoadEntryIconSelector()
    {

        if (_entryIconBuilt) return;
        var ring = _entryIconRing ??= new Services.IconRing(EntryIconScrollViewer, EntryIconPanel);
        ring.Tapped -= EntryIconRingTapped;
        ring.Tapped += EntryIconRingTapped;
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                ring.Build(IconData.GroupIconKeysInOrder(), key => new Border
                {
                    Width = 48, Height = 48, CornerRadius = new CornerRadius(12),
                    Background = App.GetBrush("AppSurfaceOverlayBrush"),
                    Tag = key,
                    Child = new Viewbox { Width = 24, Height = 24, Stretch = Stretch.Uniform, Child = new PathIcon { Data = App.CreateGeometry(IconData.GetGroupPath(key)), Foreground = App.GetBrush("IconForegroundBrush") } }
                });
                _entryIconBuilt = true;
                break;
            }
            catch (Exception)
            {

                EntryIconPanel.Children.Clear();
                _entryIconBuilt = false;
                if (attempt >= 2) throw;
            }
        }
        _entrySelectedIcon = "";
    }

    private void EntryIconRingTapped(Border border)
    {
        _entrySelectedIcon = border.Tag?.ToString() ?? "";
        _entryIconRing?.Highlight(_entrySelectedIcon);
        _entryIconRing?.CenterTo(border);
        UpdateNewEntryConfirmState();
    }


    private void ClearEntryIconSelection()
    {
        _entrySelectedIcon = "";
        _entryIconRing?.Highlight(null);
    }

    private void LoadUngroupedEntries()
    {
        UngroupedEntriesPanel.Children.Clear();


        bool singleMove = _pendingMoveEntry != null;



        var entries = new List<Border>();
        if (!singleMove)
        {



            entries.AddRange(_standaloneEntries.Where(b => b.Visibility == Visibility.Visible));
            if (_uncategorizedCard != null && EntryStackOf(_uncategorizedCard) is { } sp)
                foreach (var child in sp.Children)
                    if (child is Border b && b.Visibility == Visibility.Visible && !entries.Contains(b))
                        entries.Add(b);
        }

        foreach (var entry in entries)
        {
            string entryName = App.GetString("Memo_Entry_Untitled");
            if (entry.Child is Grid rootGrid && rootGrid.Children.Count > 0 && rootGrid.Children[0] is Grid mainRow && mainRow.Children.Count > 1 && mainRow.Children[1] is StackPanel sp && sp.Children.Count > 0 && sp.Children[0] is TextBlock tb)
                entryName = tb.Text;

            var checkBox = new CheckBox
            {
                Content = entryName,
                Tag = entry,
                Foreground = App.GetBrush("AppTextPrimaryBrush"),
                FontSize = 13
            };
            AddChildWithRetry(UngroupedEntriesPanel, checkBox);
        }





        UngroupedListSection.RowDefinitions[1].Height = new GridLength(Math.Min(84, entries.Count * 26 + 4));
        UngroupedListSection.Visibility = entries.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }







    private Border BuildGroupCapsule(Border card)
    {
        var capsule = new Border
        {
            Height = 24,
            CornerRadius = new CornerRadius(8),
            Background = App.GetBrush("AppSurfaceBrush"),
            BorderBrush = App.GetBrush("AppBorderBrush"),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(7, 0, 7, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var stack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        var mini = new Canvas { Width = 12, Height = 12, VerticalAlignment = VerticalAlignment.Center };
        Border MiniCard(double left, double top, double opacity) => new()
        {
            Width = 8,
            Height = 9,
            CornerRadius = new CornerRadius(2),
            BorderThickness = new Thickness(1),
            BorderBrush = App.GetBrush("AppTextTertiaryBrush"),
            Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
            Opacity = opacity,
        };
        var backCard = MiniCard(1, 2.5, 0.55);
        Canvas.SetLeft(backCard, 1); Canvas.SetTop(backCard, 2.5);
        var frontCard = MiniCard(3, 0, 0.90);
        Canvas.SetLeft(frontCard, 3); Canvas.SetTop(frontCard, 0);
        mini.Children.Add(backCard); mini.Children.Add(frontCard);
        var countText = new TextBlock
        {
            Text = App.GetString("Memo_Count_Zero"),
            FontSize = 11,
            Foreground = App.GetBrush("AppTextSecondaryBrush"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        _groupCountTexts[card] = countText;
        var arrow = new GroupArrow { VerticalAlignment = VerticalAlignment.Center };
        _groupArrows[card] = arrow;
        stack.Children.Add(mini); stack.Children.Add(countText); stack.Children.Add(arrow);
        capsule.Child = stack;
        return capsule;
    }


    private static Grid? GroupBodyOf(Border card)
        => card.Child is Grid g && g.Children.Count > 1 ? g.Children[1] as Grid : null;

    private static Grid? ContentHostOf(Border card)
    {
        var body = GroupBodyOf(card);
        return body is { Children.Count: > 1 } ? body.Children[1] as Grid : null;
    }


    private static StackPanel? EntryStackOf(Border card)
    {
        var host = ContentHostOf(card);
        if (host == null) return null;
        foreach (var child in host.Children)
            if (child is StackPanel sp) return sp;
        return null;
    }

    private static Grid? EmptyHintOf(Border card)
    {
        var host = ContentHostOf(card);
        if (host == null) return null;
        foreach (var child in host.Children)
            if (child is Grid g) return g;
        return null;
    }

    private Guid GroupKeyOf(Border card) => _groupIds.TryGetValue(card, out var id) ? id : Guid.Empty;

    private bool GetGroupCollapsedState(Border card)
        => _groupCollapsed.TryGetValue(GroupKeyOf(card), out var collapsed) ? collapsed : ModeDefaultCollapsed(card);



    private bool ModeDefaultCollapsed(Border card)
        => _appliedDisplayMode == MemoDisplayMode.Auto
           || (_appliedDisplayMode == MemoDisplayMode.Memory && !ReadGroupMemoryExpanded(card));



    private bool ReadGroupMemoryExpanded(Border card)
    {
        var key = GroupKeyOf(card);
        if (key == Guid.Empty)
            return App.Store?.Database.AppSettings.UngroupedCardExpanded is true;
        return FindGroup(key)?.IsExpanded is true;
    }




    private void PersistGroupMemory(Border card, bool collapsed)
    {
        var key = GroupKeyOf(card);
        if (key == Guid.Empty)
        {
            var s = App.Store?.Database.AppSettings;
            if (s != null) { s.UngroupedCardExpanded = !collapsed; App.Store?.SaveAsync(); }
            return;
        }
        var g = FindGroup(key);
        if (g != null) { g.IsExpanded = !collapsed; App.Store?.SaveAsync(); }
    }


    private void SetGroupCollapsedVisual(Border card, bool collapsed, bool animate, double durationMs = 280, double arrowDelayMs = 30)
    {
        var body = GroupBodyOf(card);
        if (body == null) return;
        bool canAnimate = animate && card.Visibility == Visibility.Visible && card.IsLoaded;
        if (canAnimate) Services.MeltAnim.Begin(body, expand: !collapsed, durationMs: durationMs);
        else Services.MeltAnim.SetInstant(body, !collapsed);
        if (_groupArrows.TryGetValue(card, out var arrow))
            arrow.SetExpanded(!collapsed, canAnimate, durationMs, arrowDelayMs);
    }


    private void SetGroupCollapsed(Border card, bool collapsed, bool animate, double durationMs = 280, double arrowDelayMs = 30)
    {
        if (!_groupIds.ContainsKey(card) && !ReferenceEquals(card, _uncategorizedCard)) return;
        _groupCollapsed[GroupKeyOf(card)] = collapsed;
        SetGroupCollapsedVisual(card, collapsed, animate, durationMs, arrowDelayMs);
    }

    private void ToggleGroupCollapsed(Border card)
    {
        bool collapsed = GetGroupCollapsedState(card);
        SetGroupCollapsed(card, !collapsed, animate: true);
        if (_appliedDisplayMode == MemoDisplayMode.Memory) PersistGroupMemory(card, !collapsed);
    }


    private void InitializeGroupCollapsed(Border card, bool expandNew)
    {
        bool collapsed;
        if (!_groupCollapsed.TryGetValue(GroupKeyOf(card), out collapsed))
        {
            if (_appliedDisplayMode == MemoDisplayMode.Memory)
            {



                collapsed = expandNew && GroupKeyOf(card) != Guid.Empty ? false : !ReadGroupMemoryExpanded(card);
            }
            else
            {
                collapsed = expandNew ? false : _appliedDisplayMode == MemoDisplayMode.Auto;
            }
            _groupCollapsed[GroupKeyOf(card)] = collapsed;
        }
        SetGroupCollapsedVisual(card, collapsed, animate: false);
    }




    private void ApplyMemoDisplayMode(string mode, bool animate)
    {
        _appliedDisplayMode = MemoDisplayMode.Normalize(mode);
        _groupCollapsed.Clear();
        foreach (var child in GroupsContainer.Children)
        {
            if (child is not Border card) continue;
            bool isContainer = _groupIds.ContainsKey(card) || ReferenceEquals(card, _uncategorizedCard);
            if (!isContainer) continue;
            bool collapsed = _appliedDisplayMode == MemoDisplayMode.Memory
                ? !ReadGroupMemoryExpanded(card)
                : _appliedDisplayMode == MemoDisplayMode.Auto;
            _groupCollapsed[GroupKeyOf(card)] = collapsed;
            SetGroupCollapsedVisual(card, collapsed, animate);
        }
    }



    public void ApplyMemoDisplayModeFromSettings(bool animate)
    {
        var mode = MemoDisplayMode.Normalize(App.Store?.Database.AppSettings.MemoCardDisplayMode);
        if (mode == _appliedDisplayMode) return;
        ApplyMemoDisplayMode(mode, animate && IsLoaded);
    }

    private Border CreateGroupCard(string groupName, string groupIconKey)
    {
        var card = new Border
        {
            CornerRadius = new CornerRadius(12),
            Background = App.GetBrush("AppSurfaceOverlayBrush"),
            BorderBrush = new SolidColorBrush(App.GetBrush("AppBorderBrush").Color),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16, 12, 16, 12),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top
        };


        card.IsTabStop = true;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(card, groupName);
        card.KeyDown += (_, e) =>
        {
            if (e.Key is not (Windows.System.VirtualKey.Enter or Windows.System.VirtualKey.Space)) return;
            e.Handled = true;
            OnCardHeaderClick(card);
        };
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = 28 });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var titleGrid = new Grid { MinHeight = 28 };
        titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var icon = new Viewbox { Width = 18, Height = 18, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center, Child = new PathIcon { Data = App.CreateGeometry(IconData.GetGroupPath(groupIconKey)), Foreground = App.GetBrush("IconForegroundBrush") } };
        Grid.SetColumn(icon, 0);
        var nameText = new TextBlock { Text = groupName, FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = App.GetBrush("AppTextPrimaryBrush"), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(8, 0, 0, 0) };
        Grid.SetColumn(nameText, 1);
        var rightPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        var pinIcon = new Viewbox { Width = 16, Height = 16, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed, Child = new PathIcon { Data = App.CreateGeometry(IconData.CardPin), Foreground = new SolidColorBrush(PaperTheme.BrandColor) } };
        rightPanel.Children.Add(pinIcon);
        var starIcon = new Viewbox { Width = 16, Height = 16, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed, Child = new PathIcon { Data = App.CreateGeometry(IconData.CardStar), Foreground = new SolidColorBrush(PaperTheme.BrandColor) } };
        rightPanel.Children.Add(starIcon);


        rightPanel.Children.Add(BuildGroupCapsule(card));
        Grid.SetColumn(rightPanel, 2);
        _pinIcons[card] = pinIcon; _starIcons[card] = starIcon; _groupNameTexts[card] = nameText;
        _groupData[card] = (groupName, groupIconKey);
        titleGrid.Children.Add(icon); titleGrid.Children.Add(nameText); titleGrid.Children.Add(rightPanel);
        Grid.SetRow(titleGrid, 0);



        var body = new Grid();
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var divider = new Border { Height = 1, Background = App.GetBrush("AppBorderBrush"), Margin = new Thickness(0, 8, 0, 0), Opacity = 0.3 };
        Grid.SetRow(divider, 0);
        var contentHost = new Grid();
        Grid.SetRow(contentHost, 1);
        var entryStack = new StackPanel { Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };
        var emptyHint = new Grid { MinHeight = 100, Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Visible };
        var emptyStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Spacing = 8 };



        emptyStack.Children.Add(new TextBlock { Text = "\uE721", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 28, Foreground = App.GetBrush("AppTextTertiaryBrush"), HorizontalAlignment = HorizontalAlignment.Center });
        emptyStack.Children.Add(new TextBlock { Text = App.GetString("Memo_Group_Empty_Tip"), HorizontalAlignment = HorizontalAlignment.Center, FontSize = 13, Foreground = App.GetBrush("AppTextSecondaryBrush") });
        emptyStack.Children.Add(new TextBlock { Text = App.GetString("Memo_Group_Empty_Hint"), HorizontalAlignment = HorizontalAlignment.Center, FontSize = 12, Foreground = App.GetBrush("AppTextTertiaryBrush") });
        emptyHint.Children.Add(emptyStack);
        contentHost.Children.Add(entryStack); contentHost.Children.Add(emptyHint);
        body.Children.Add(divider); body.Children.Add(contentHost);
        Grid.SetRow(body, 1);

        grid.Children.Add(titleGrid); grid.Children.Add(body);
        card.Child = grid;
        var translate = new TranslateTransform { Y = 0 }; card.RenderTransform = translate;
        var borderBrush = App.GetBrush("AppBorderBrush");
        var hoverBorderColor = Color.FromArgb(
            (byte)Math.Min(borderBrush.Color.A + 0x30, 0xFF),
            borderBrush.Color.R,
            borderBrush.Color.G,
            borderBrush.Color.B);
        var baseBorderColor = borderBrush.Color;
        card.PointerEntered += (s, e) => { if (_dragging) return; if (card.BorderBrush is SolidColorBrush sb) sb.Color = hoverBorderColor; if (App.IsAnimationsEnabled && App.IsHoverLiftEnabled && card.RenderTransform is TranslateTransform) { var st = new Storyboard(); var la = new DoubleAnimation { To = -3, Duration = TimeSpan.FromMilliseconds(200), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }; Storyboard.SetTarget(la, translate); Storyboard.SetTargetProperty(la, "Y"); st.Children.Add(la); st.Begin(); } };
        card.PointerExited += (s, e) => { if (_dragging) return; if (card.BorderBrush is SolidColorBrush sb) sb.Color = baseBorderColor; if (App.IsAnimationsEnabled && App.IsHoverLiftEnabled && card.RenderTransform is TranslateTransform) { var st = new Storyboard(); var la = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(300), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }; Storyboard.SetTarget(la, translate); Storyboard.SetTargetProperty(la, "Y"); st.Children.Add(la); st.Begin(); } };
        card.ContextRequested += (s, e) =>
        {

            if (ReferenceEquals(_pressArmedCard, card) || (_dragging && ReferenceEquals(_dragCard, card))) { e.Handled = true; return; }
            e.Handled = true; _currentGroupCard = card; bool ip = card == _pinnedGroupCard; bool starred = _starredCards.Contains(card);
            var pos = e.TryGetPosition(card, out var p) ? p : new Point(0, 0);
            App.ShowContextMenuDeferred(card, pos, () => BuildGroupCardContextMenu(card, ip, starred));
        };
        AttachCardDrag(card);
        return card;
    }

    private void UpdateGroupCount(Border groupCard)
    {
        if (groupCard == null || !_groupCountTexts.TryGetValue(groupCard, out var ct)) return;
        int count = 0;
        if (EntryStackOf(groupCard) is { } entryStack)
            foreach (var c in entryStack.Children)
                if (c.Visibility == Visibility.Visible) count++;
        ct.Text = string.Format(App.GetString("Memo_Count_N"), count);
    }



    public void ApplyCardFilters()
    {
        string wsId = App.CurrentWorkspaceId;
        bool wsActive = !string.IsNullOrEmpty(wsId);
        var db = App.Store?.Database;



        Dictionary<Guid, string>? wsById = null;
        if (wsActive && db != null)
        {
            wsById = new Dictionary<Guid, string>();
            foreach (var e in db.MemoEntries) wsById[e.Id] = e.WorkspaceId ?? "";
        }





        foreach (var texts in _maskedFieldTexts.Values) RestoreFieldMasks(texts);

        foreach (var child in GroupsContainer.Children)
        {
            if (child is Border eb && _entryIds.TryGetValue(eb, out var eid))
            {
                eb.Visibility = EntryMatchesWorkspace(eid, wsActive, wsId, wsById) ? Visibility.Visible : Visibility.Collapsed;
            }
            else if (child is Border gb && _groupIds.ContainsKey(gb))
            {
                int visibleCount = 0;
                if (EntryStackOf(gb) is { } sp)
                {
                    foreach (var c in sp.Children)
                        if (c is Border sc && _entryIds.TryGetValue(sc, out var sid))
                        {
                            bool vis = EntryMatchesWorkspace(sid, wsActive, wsId, wsById);
                            sc.Visibility = vis ? Visibility.Visible : Visibility.Collapsed;
                            if (vis) visibleCount++;
                        }
                }


                gb.Visibility = visibleCount > 0 || !wsActive ? Visibility.Visible : Visibility.Collapsed;
                if (EmptyHintOf(gb) is { } eh)
                    eh.Visibility = visibleCount > 0 ? Visibility.Collapsed : Visibility.Visible;
                UpdateGroupCount(gb);
            }
            else if (child == _uncategorizedCard && _uncategorizedCard != null && EntryStackOf(_uncategorizedCard) is { } cp)
            {
                int visibleCount = 0;
                foreach (var c in cp.Children)
                    if (c is Border sc && _entryIds.TryGetValue(sc, out var sid))
                    {
                        bool vis = EntryMatchesWorkspace(sid, wsActive, wsId, wsById);
                        sc.Visibility = vis ? Visibility.Visible : Visibility.Collapsed;
                        if (vis) visibleCount++;
                    }
                _uncategorizedCard.Visibility = visibleCount > 0 ? Visibility.Visible : Visibility.Collapsed;
                UpdateGroupCount(_uncategorizedCard);
            }
        }

        UpdateHintVisibility();
    }

    private bool EntryMatchesWorkspace(Guid eid, bool wsActive, string wsId, Dictionary<Guid, string>? wsById)
    {
        if (!wsActive) return true;
        if (wsById == null) return true;


        return wsById.TryGetValue(eid, out var cw) && cw == wsId;
    }

    private void UpdateHintVisibility()
    {


        if (_renderInProgress) { HintText.Visibility = Visibility.Collapsed; return; }
        bool anyVisible = false;
        foreach (var c in GroupsContainer.Children)
            if (c.Visibility == Visibility.Visible) { anyVisible = true; break; }
        if (anyVisible) { HintText.Visibility = Visibility.Collapsed; return; }



        var inWorkspace = !string.IsNullOrEmpty(App.CurrentWorkspaceId);
        var title = inWorkspace ? App.GetString("Workspace_EmptyHint") : App.GetString("Memo_Empty_Tip");
        var sub = inWorkspace ? App.GetString("Workspace_EmptySub") : App.GetString("Memo_Empty_Sub");
        HintText.Content = Novara.Services.EmptyHintBuilder.Build(
            Novara.Services.EmptyStateArt.ClickBody, Novara.Services.EmptyStateArt.ClickAccent, 1024, 1024,
            title, sub);
        HintText.Visibility = Visibility.Visible;
    }


    private static string TypeLabel(string type) => type switch
    {
        "邮箱" => App.GetString("Memo_Type_Email"),
        "账户" => App.GetString("Memo_Type_Account"),
        "API Key" => App.GetString("Memo_Type_ApiKey"),
        "网站" => App.GetString("Memo_Type_Website"),
        "银行卡" => App.GetString("Memo_Type_BankCard"),
        "WiFi" => App.GetString("Memo_Type_Wifi"),
        "证件" => App.GetString("Memo_Type_IdCard"),
        "自定义" => App.GetString("Memo_Type_Custom"),
        _ => type
    };












    private const string FieldMask = MemoFieldMask.Mask;

    private static bool IsMaskedLabel(string label) => MemoFieldMask.IsMaskedLabel(label);


    private static void RestoreFieldMasks(List<TextBlock> maskedTexts)
    {
        foreach (var tb in maskedTexts)
            if (tb.Tag is string) { tb.Text = FieldMask; tb.CharacterSpacing = 150; }
    }

    private static string FieldLabelText(string label) => label switch
    {
        "邮箱地址" => App.GetString("Memo_Field_EmailAddr"),
        "邮箱密码" => App.GetString("Memo_Field_EmailPwd"),
        "账号" => App.GetString("Memo_Field_Account"),
        "密码" => App.GetString("Memo_Field_Password"),
        "API Key" => App.GetString("Memo_Type_ApiKey"),
        "URL" => App.GetString("Memo_Field_Url"),
        "网址" => App.GetString("Memo_Field_Website"),
        "模型 ID" => App.GetString("Memo_Field_ModelIdShort"),
        "备注" => App.GetString("Common_Label_Note"),
        "卡号" => App.GetString("Memo_Field_CardNumber"),
        "持卡人" => App.GetString("Memo_Field_CardHolder"),
        "有效期" => App.GetString("Memo_Field_Expiry"),
        "CVV" => App.GetString("Memo_Field_Cvv"),
        "网络名" => App.GetString("Memo_Field_Ssid"),
        "证件号" => App.GetString("Memo_Field_IdNumber"),
        "姓名" => App.GetString("Memo_Field_FullName"),
        "签发机构" => App.GetString("Memo_Field_Issuer"),
        "信息" => App.GetString("Memo_Entry_InfoLabel"),
        _ => label
    };



    private TextBox? FieldSlotFor(string type, string label) => type switch
    {
        "邮箱" => label switch { "邮箱地址" => FormField2TextBox, "邮箱密码" => FormField3TextBox, "备注" => FormField4TextBox, _ => null },
        "账户" => label switch { "账号" => FormField2TextBox, "密码" => FormField3TextBox, "网址" => FormField4TextBox, "备注" => FormField5TextBox, _ => null },
        "API Key" => label switch { "API Key" => FormField2TextBox, "URL" => FormField3TextBox, "模型 ID" => FormField4TextBox, "备注" => FormField5TextBox, _ => null },
        "网站" => label switch { "网址" => FormField2TextBox, "账号" => FormField3TextBox, "密码" => FormField4TextBox, "备注" => FormField5TextBox, _ => null },
        "银行卡" => label switch { "卡号" => FormField2TextBox, "持卡人" => FormField3TextBox, "有效期" => FormField4TextBox, "CVV" => FormField5TextBox, "密码" => FormField6TextBox, "备注" => FormField7TextBox, _ => null },
        "WiFi" => label switch { "网络名" => FormField2TextBox, "密码" => FormField3TextBox, "备注" => FormField4TextBox, _ => null },
        "证件" => label switch { "证件号" => FormField2TextBox, "姓名" => FormField3TextBox, "签发机构" => FormField4TextBox, "有效期" => FormField5TextBox, "备注" => FormField6TextBox, _ => null },
        _ => null
    };


    private bool EntryContentChanged(string type)
    {
        if (type == "自定义")
        {
            if (CustomNameTextBox.Text.Trim() != _editOrigName) return true;
            if (_entrySelectedIcon != _editOrigIcon) return true;

            string curTotp = TotpTextBox.Text.Trim();
            string origTotp = _editOrigFields.FirstOrDefault(f => f.label == "TOTP").value ?? "";
            if (curTotp != origTotp) return true;
            var cur = new List<string>();
            if (!string.IsNullOrWhiteSpace(CustomInfoTextBox_0.Text)) cur.Add(CustomInfoTextBox_0.Text.Trim());
            foreach (var child in CustomInfoDynamicPanel.Children)
                if (child is TextBox tb && !string.IsNullOrWhiteSpace(tb.Text)) cur.Add(tb.Text.Trim());



            var orig = _editOrigFields.Where(f => f.label != "TOTP").Select(f => f.value).ToList();
            if (cur.Count != orig.Count) return true;
            for (int i = 0; i < cur.Count; i++) if (cur[i] != orig[i]) return true;
            return false;
        }

        if (EntryTypeFieldLabels.TryGetValue(type, out var labels))
        {
            if (EntryNameTextBox.Text.Trim() != _editOrigName) return true;
            foreach (var label in labels)
            {
                if (IsHiddenModelField(label)) continue;
                string cur = FieldSlotFor(type, label)?.Text.Trim() ?? "";
                string orig = _editOrigFields.FirstOrDefault(f => f.label == label).value ?? "";
                if (cur != orig) return true;
            }

            string curTotp = TotpTextBox.Text.Trim();
            string origTotp = _editOrigFields.FirstOrDefault(f => f.label == "TOTP").value ?? "";
            if (curTotp != origTotp) return true;
            return false;
        }

        return true;
    }

    private Border CreateEntryCard(string type, string name, string keyInfo, List<(string label, string value, bool canCopy)> fields, string iconKey = "")
    {

        var typeIconGeom = App.CreateGeometry(type switch { "邮箱" => IconData.Email, "账户" => IconData.Account[0] + " " + IconData.Account[1], "API Key" => "M640.45 480.574c17.496 0 31.713 14.041 31.996 31.47l0.004 0.53V811.05c0 88.338-71.612 159.95-159.95 159.95-87.454 0-158.516-70.187-159.929-157.305l-0.021-2.645v-43.29c0-17.673 14.327-32 32-32 17.496 0 31.713 14.042 31.996 31.47l0.004 0.53v43.29c0 52.991 42.958 95.95 95.95 95.95 52.462 0 95.09-42.104 95.937-94.364l0.013-1.586V512.574c0-17.674 14.327-32 32-32zM256.357 352.55c17.673 0 32 14.327 32 32 0 17.496-14.042 31.713-31.47 31.995l-0.53 0.005h-42.745c-52.786 0-95.612 42.94-95.612 95.95 0 52.48 41.974 95.09 94.031 95.938l1.581 0.012H512.5c17.673 0 32 14.327 32 32 0 17.497-14.042 31.714-31.47 31.996l-0.53 0.004H213.612c-88.17 0-159.612-71.63-159.612-159.95 0-87.436 70.02-158.516 156.972-159.929l2.64-0.021h42.745z m554.454 0C899.268 352.55 971 424.15 971 512.5c0 87.468-70.305 158.517-157.54 159.929l-2.649 0.021h-40.997c-17.673 0-32-14.327-32-32 0-17.496 14.042-31.713 31.47-31.995l0.53-0.005h40.997c53.137 0 96.189-42.971 96.189-95.95 0-52.449-42.195-95.09-94.598-95.937l-1.59-0.013H512.5c-17.673 0-32-14.327-32-32 0-17.497 14.042-31.713 31.47-31.996l0.53-0.004h298.311zM512.5 54c87.454 0 158.516 70.187 159.929 157.305l0.021 2.645v42.772c0 17.673-14.327 32-32 32-17.496 0-31.713-14.042-31.996-31.47l-0.004-0.53V213.95c0-52.992-42.958-95.95-95.95-95.95-52.462 0-95.09 42.104-95.937 94.364l-0.013 1.586v297.212c0 17.673-14.327 32-32 32-17.496 0-31.713-14.042-31.996-31.471l-0.004-0.53v-297.21C352.55 125.611 424.162 54 512.5 54z", "网站" => IconData.Website, "银行卡" => IconData.BankCard, "WiFi" => string.Join(" ", IconData.WiFi), "证件" => string.Join(" ", IconData.IdCard), _ => !string.IsNullOrEmpty(iconKey) ? IconData.GetGroupPath(iconKey) : IconData.Custom });
        var card = new Border { CornerRadius = new CornerRadius(14), Background = App.GetBrush("AppSurfaceOverlayBrush"), BorderBrush = new SolidColorBrush(App.GetBrush("AppBorderBrush").Color), BorderThickness = new Thickness(1), Padding = new Thickness(12, 10, 12, 10), HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Top };

        card.IsTabStop = true;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(card, name);
        card.KeyDown += (_, e) =>
        {
            if (e.Key is not (Windows.System.VirtualKey.Enter or Windows.System.VirtualKey.Space)) return;
            e.Handled = true;
            OnCardHeaderClick(card);
        };
        var rootGrid = new Grid(); rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var mainRow = new Grid(); mainRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); mainRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); mainRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); mainRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); mainRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); mainRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var typeIconViewbox = new Viewbox { Width = 24, Height = 24, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, -2, 10, 0), Child = new PathIcon { Data = typeIconGeom, Foreground = App.GetBrush("IconForegroundBrush") } };
        Grid.SetColumn(typeIconViewbox, 0);
        var infoPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        infoPanel.Children.Add(new TextBlock { Text = name, FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = App.GetBrush("AppTextPrimaryBrush"), TextTrimming = TextTrimming.CharacterEllipsis });





        infoPanel.Children.Add(new TextBlock { Text = MemoFieldMask.MaskedKeyInfo(type, keyInfo, fields.Select(f => (f.label, f.value))), FontSize = 11, Foreground = App.GetBrush("AppTextTertiaryBrush"), TextTrimming = TextTrimming.CharacterEllipsis });
        Grid.SetColumn(infoPanel, 1);

        var entryPinIcon = new Viewbox
        {
            Width = 16, Height = 16,
            Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(0, 0, 12, 0),
            Child = new PathIcon
            {
                Data = App.CreateGeometry(IconData.CardPin),
                Foreground = new SolidColorBrush(PaperTheme.BrandColor)
            }
        };
        Grid.SetColumn(entryPinIcon, 2);

        var entryStarIcon = new Viewbox
        {
            Width = 16, Height = 16,
            Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
            Margin = new Thickness(0, 0, 12, 0),
            Child = new PathIcon
            {
                Data = App.CreateGeometry(IconData.CardStar),
                Foreground = new SolidColorBrush(PaperTheme.BrandColor)
            }
        };
        Grid.SetColumn(entryStarIcon, 3);

        var expandedGrid = new Grid { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 12, 0, 0) }; expandedGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); expandedGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var maskedTexts = new List<TextBlock>();
        _maskedFieldTexts[card] = maskedTexts;


        Button? apiDetectBtn = null;
        Button? modelManageBtn = null;
        if (type == "API Key")
        {
            var manageBtnContent = new Viewbox { Width = 16, Height = 16, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = new PathIcon { Data = App.CreateGeometry(string.Join(" ", IconData.ModelManage)), Foreground = App.GetBrush("IconForegroundBrush") } };
            modelManageBtn = new Button { Width = 32, Height = 32, Style = (Style)Application.Current.Resources["NovaraIconButtonStyle"], VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0), Content = manageBtnContent, IsTabStop = false };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(modelManageBtn, App.GetString("Memo_ModelManage_Button"));
            modelManageBtn.Click += (_, _) => ShowModelManageDialog(card);
            Grid.SetColumn(modelManageBtn, 4);

            var detectBtnContent = new Viewbox { Width = 16, Height = 16, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = new PathIcon { Data = App.CreateGeometry(IconData.ApiDetect), Foreground = App.GetBrush("IconForegroundBrush") } };
            apiDetectBtn = new Button { Width = 32, Height = 32, Style = (Style)Application.Current.Resources["NovaraIconButtonStyle"], VerticalAlignment = VerticalAlignment.Center, Content = detectBtnContent, IsTabStop = false };




            var detectMenu = new MenuFlyout();
            detectMenu.MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"];
            var quickMi = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = App.GetString("Menu_Detect") };
            quickMi.Click += (s2, e2) => ShowApiCheckDialog(card);
            var normalMi = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = App.GetString("Menu_ApiStatusDiag") };
            normalMi.Click += (s2, e2) => ShowApiDiagConfirm(card);
            var deepMi = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = App.GetString("Menu_RelayProbe") };
            deepMi.Click += (s2, e2) => ShowRelayProbeConfirm(card);


            var historyMi = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = App.GetString("Memo_Api_History") };
            historyMi.Click += (s2, e2) => ShowApiProbeHistoryOverlay();
            detectMenu.Items.Add(quickMi); detectMenu.Items.Add(normalMi); detectMenu.Items.Add(deepMi); detectMenu.Items.Add(historyMi);
            apiDetectBtn.Flyout = detectMenu;
            Grid.SetColumn(apiDetectBtn, 5);
        }


        Button? openSiteBtn = null;
        if (type == "网站" && !string.IsNullOrWhiteSpace(keyInfo))
        {
            var openBtnContent = new Viewbox { Width = 16, Height = 16, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = new PathIcon { Data = App.CreateGeometry(IconData.OpenWebsite), Foreground = App.GetBrush("IconForegroundBrush") } };
            openSiteBtn = new Button { Width = 32, Height = 32, Style = (Style)Application.Current.Resources["NovaraIconButtonStyle"], VerticalAlignment = VerticalAlignment.Center, Content = openBtnContent, IsTabStop = false };

            openSiteBtn.Click += (_, _) => OpenWebsite(keyInfo);
            Grid.SetColumn(openSiteBtn, 4);
        }
        mainRow.Children.Add(typeIconViewbox); mainRow.Children.Add(infoPanel); mainRow.Children.Add(entryPinIcon); mainRow.Children.Add(entryStarIcon); if (modelManageBtn != null) mainRow.Children.Add(modelManageBtn); if (apiDetectBtn != null) mainRow.Children.Add(apiDetectBtn); if (openSiteBtn != null) mainRow.Children.Add(openSiteBtn); Grid.SetRow(mainRow, 0);
        _entryPinIcons[card] = entryPinIcon;
        _entryStarIcons[card] = entryStarIcon;
        _entryData[card] = (type, name, keyInfo, fields);
        var divider2 = new Border { Height = 1, Background = App.GetBrush("AppBorderBrush"), Opacity = 0.3, Margin = new Thickness(0, 0, 0, 10) }; Grid.SetRow(divider2, 0);
        var fieldsPanel = new StackPanel { Spacing = 14 };
        card.Tag = fieldsPanel;
        BuildEntryFieldRows(fieldsPanel, fields, maskedTexts);
        Grid.SetRow(fieldsPanel, 1); expandedGrid.Children.Add(divider2); expandedGrid.Children.Add(fieldsPanel); Grid.SetRow(expandedGrid, 1);
        rootGrid.Children.Add(mainRow); rootGrid.Children.Add(expandedGrid); card.Child = rootGrid;



        var translate = new TranslateTransform { Y = 0 }; card.RenderTransform = translate;
        var borderBrush = App.GetBrush("AppBorderBrush");
        var hoverBorderColor = Color.FromArgb(
            (byte)Math.Min(borderBrush.Color.A + 0x30, 0xFF),
            borderBrush.Color.R,
            borderBrush.Color.G,
            borderBrush.Color.B);
        var baseBorderColor = borderBrush.Color;
        card.PointerEntered += (s, e) => { e.Handled = true; if (_dragging) return; if (card.BorderBrush is SolidColorBrush sb) sb.Color = hoverBorderColor; if (App.IsAnimationsEnabled && App.IsHoverLiftEnabled && card.RenderTransform is TranslateTransform) { var st = new Storyboard(); var la = new DoubleAnimation { To = -3, Duration = TimeSpan.FromMilliseconds(200), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }; Storyboard.SetTarget(la, translate); Storyboard.SetTargetProperty(la, "Y"); st.Children.Add(la); st.Begin(); } };
        card.PointerExited += (s, e) => { e.Handled = true; if (_dragging) return; if (card.BorderBrush is SolidColorBrush sb) sb.Color = baseBorderColor; if (App.IsAnimationsEnabled && App.IsHoverLiftEnabled && card.RenderTransform is TranslateTransform) { var st = new Storyboard(); var la = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(300), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }; Storyboard.SetTarget(la, translate); Storyboard.SetTargetProperty(la, "Y"); st.Children.Add(la); st.Begin(); } };

        card.ContextRequested += (s, e) =>
        {
            if (ReferenceEquals(_pressArmedCard, card) || (_dragging && ReferenceEquals(_dragCard, card))) { e.Handled = true; return; }
            e.Handled = true;
            var menuPos = e.TryGetPosition(card, out var p) ? p : new Point(0, 0);
            App.ShowContextMenuDeferred(card, menuPos, BuildMenu);

            MenuFlyout BuildMenu()
            {
            var m = new MenuFlyout();
            m.MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"];

            var editMi = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = App.GetString("Menu_Edit"), Icon = new PathIcon { Data = App.CreateGeometry(IconData.Edit[0] + " " + IconData.Edit[1]), Foreground = App.GetBrush("IconForegroundBrush") } };
            editMi.Click += (s2, e2) =>
            {


                m.Hide();
                try { DispatcherQueue.TryEnqueue(() => BeginEditEntry(card)); }
                catch (Exception ex) { CrashLogger.LogNote("MemoEditMenu", ex.Message); }
            };

            bool entryPinned = _pinnedEntryCards.Contains(card);
            var pinMi = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = entryPinned ? App.GetString("Menu_Unpin") : App.GetString("Menu_Pin"), Icon = new PathIcon { Data = App.CreateGeometry(entryPinned ? IconData.Unpin : IconData.Pin), Foreground = App.GetBrush("IconForegroundBrush") } };
            pinMi.Click += (s2, e2) => { if (entryPinned) UnpinEntryCard(card); else PinEntryCard(card); };

            var starMi = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = _starredEntries.Contains(card) ? App.GetString("Menu_Unstar") : App.GetString("Menu_Star"), Icon = new PathIcon { Data = App.CreateGeometry(_starredEntries.Contains(card) ? IconData.Unstar : IconData.Star), Foreground = App.GetBrush("IconForegroundBrush") } };
            starMi.Click += (s2, e2) => { if (_starredEntries.Contains(card)) UnstarEntryCard(card); else StarEntryCard(card); };

            bool inGroup = _entriesInGroup.Contains(card);
            var moveSub = new MenuFlyoutSubItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutSubItemStyle"], Text = inGroup ? App.GetString("Menu_MoveOut") : App.GetString("Menu_MoveIn"), Icon = new PathIcon { Data = App.CreateGeometry(inGroup ? IconData.MoveOut[0] + " " + IconData.MoveOut[1] : IconData.MoveIn[0] + " " + IconData.MoveIn[1]), Foreground = App.GetBrush("IconForegroundBrush") } };

            if (inGroup)
            {

                var owningGroup = FindOwningGroupCard(card);
                foreach (var child in GroupsContainer.Children)
                {
                    if (child is Border gb && !ReferenceEquals(gb, owningGroup) && _groupNameTexts.ContainsKey(gb))
                    {
                        var gn = _groupNameTexts[gb].Text;
                        var gIcon = _groupData.TryGetValue(gb, out var gd) ? gd.iconKey : "";
                        var gItem = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = gn, Icon = new PathIcon { Data = App.CreateGeometry(IconData.GetGroupPath(gIcon)), Foreground = App.GetBrush("IconForegroundBrush") } };
                        gItem.Click += (s3, e3) => MoveEntryToGroup(card, gb);
                        moveSub.Items.Add(gItem);
                    }
                }
                var uncatItem = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = App.GetString("Memo_Group_Uncategorized"), Icon = new PathIcon { Data = App.CreateGeometry(IconData.UncategorizedTag), Foreground = App.GetBrush("IconForegroundBrush") } };
                uncatItem.Click += (s3, e3) => MoveEntryOut(card);
                moveSub.Items.Add(uncatItem);
            }
            else
            {

                bool hasGroup = false;
                foreach (var child in GroupsContainer.Children)
                {
                    if (child is Border gb && gb != card && _groupNameTexts.ContainsKey(gb))
                    {
                        hasGroup = true;
                        var gn = _groupNameTexts[gb].Text;
                        var gIcon = _groupData.TryGetValue(gb, out var gd) ? gd.iconKey : "";
                        var gItem = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = gn, Icon = new PathIcon { Data = App.CreateGeometry(IconData.GetGroupPath(gIcon)), Foreground = App.GetBrush("IconForegroundBrush") } };
                        gItem.Click += (s3, e3) => MoveEntryToGroup(card, gb);
                        moveSub.Items.Add(gItem);
                    }
                }
                if (!hasGroup)
                {
                    var newGroupItem = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = App.GetString("Menu_NewGroup_More"), Icon = new PathIcon { Data = App.CreateGeometry(IconData.NewGroup), Foreground = App.GetBrush("IconForegroundBrush") } };
                    newGroupItem.Click += (s3, e3) =>
                    {
                        _pendingMoveEntry = card;
                        UngroupedListSection.Visibility = Visibility.Collapsed;
                        OpenNewGroupDialog(keepPendingMove: true);
                    };
                    moveSub.Items.Add(newGroupItem);
                }
            }

            var sep = new MenuFlyoutSeparator();
            var delMi = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = App.GetString("Menu_Delete"), Foreground = App.GetBrush("AppDangerTextBrush"), Icon = new PathIcon { Data = App.CreateGeometry(IconData.SoftDelete), Foreground = App.GetBrush("AppDangerTextBrush") } };

            delMi.Click += (s2, e2) => { m.Hide(); DispatcherQueue.TryEnqueue(() => { _currentEntryCard = card; OpenDeleteConfirmDialog(isGroup: false); }); };

            m.Items.Add(pinMi);
            m.Items.Add(starMi);


            m.Items.Add(moveSub);
            m.Items.Add(editMi);
            m.Items.Add(sep);
            m.Items.Add(delMi);
            return m;
            }
        };

        AttachCardDrag(card);
        return card;
    }



    private void BeginEditEntry(Border card)
    {
        try
        {
            if (!_entryIds.TryGetValue(card, out var entryId))
            {
                App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
                return;
            }
            var me = FindEntry(entryId);
            if (me == null || me.IsDeleted)
            {
                App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
                return;
            }

            _editingEntryCard = card;
            var type = me.Type;
            var name = me.Name;
            var fields = me.Fields.Select(f => (label: f.Label, value: f.Value)).ToList();

            _editOrigName = name;
            _editOrigIcon = me.IconKey ?? "";
            _editOrigFields = fields;



            OpenNewEntryDialog(keepEditing: true);

            _selectedEntryType = type;
            EntryTypeButtonText.Text = TypeLabel(type);
            EntryTypeButtonText.Foreground = App.GetBrush("AppTextPrimaryBrush");
            ApplyEntryFormLayoutWithRetry(type);
            if (type == "自定义")
            {
                CustomNameTextBox.Text = name;

                var infoFields = fields.Where(f => f.label != "TOTP").ToList();
                CustomInfoTextBox_0.Text = infoFields.Count > 0 ? infoFields[0].value : "";
                TotpTextBox.Text = fields.FirstOrDefault(f => f.label == "TOTP").value ?? "";


                ClearEntryIconSelection();
                _entrySelectedIcon = me.IconKey ?? "";
                if (!string.IsNullOrEmpty(_entrySelectedIcon) && _entryIconRing != null)
                {
                    if (_entryIconRing.FindByTag(_entrySelectedIcon) is Border match) _entryIconRing.CenterTo(match);
                    _entryIconRing.Highlight(_entrySelectedIcon);
                }

                CustomInfoDynamicPanel.Children.Clear();
                _customInfoCount = 1;
                for (int i = 1; i < infoFields.Count; i++)
                {
                    var dtb = CreateCustomInfoTextBox(_customInfoCount);
                    dtb.Text = infoFields[i].value;
                    AddChildWithRetry(CustomInfoDynamicPanel, dtb);
                    _customInfoCount++;
                }
                UpdateCustomInfoButtonVisibility();
            }
            else
            {
                EntryNameTextBox.Text = name;
                foreach (var f in fields)
                {
                    if (IsHiddenModelField(f.label)) continue;
                    if (f.label == "TOTP") { TotpTextBox.Text = f.value; continue; }
                    var slot = FieldSlotFor(type, f.label);
                    if (slot != null) slot.Text = f.value;
                }
            }

            UpdateNewEntryConfirmState();
        }
        catch (Exception ex)
        {
            CrashLogger.LogException("MemoEditForm", ex);


            NewEntryDialogShowAnimation.Stop();
            NewEntryDialogHideAnimation.Stop();
            if (NewEntryDialogOverlay.Visibility == Visibility.Visible)
            {
                NewEntryDialogOverlay.Visibility = Visibility.Collapsed;
                if (_entryDialogVeilShown) DialogDepth.VeilHideImmediate();
                _entryDialogVeilShown = false;
            }
            _editingEntryCard = null!;
            _targetGroupCard = null!;
            App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
        }
    }




        private void StartEntryMelt(Grid panel, bool expand) => Services.MeltAnim.Begin(panel, expand, 12.0);


        private bool GetEntryExpanded(Border card) => _entryExpand.TryGetValue(card, out var v) && v;

        private static Grid? EntryExpandedGridOf(Border card)
            => card.Child is Grid g && g.Children.Count > 1 ? g.Children[1] as Grid : null;

        private void SetEntryExpanded(Border card, bool expanded, bool animate)
        {
            _entryExpand[card] = expanded;
            if (!expanded && _maskedFieldTexts.TryGetValue(card, out var maskedTexts))
                RestoreFieldMasks(maskedTexts);
            SetEntryExpandedVisual(card, expanded, animate);
        }


        private void SetEntryExpandedVisual(Border card, bool expanded, bool animate)
        {
            var panel = EntryExpandedGridOf(card);
            if (panel == null) return;
            if (animate) StartEntryMelt(panel, expanded);
            else
            {
                Services.MeltAnim.Cancel(panel);
                Services.MeltAnim.SetInstant(panel, expanded);
                panel.Margin = new Thickness(0, expanded ? 12 : 0, 0, 0);
            }
        }

    private void CopyToClipboardButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string text) CopyTextToClipboard(text);
    }

    private void CopyTextToClipboard(string text)
    {


        if ((text ?? "").Trim().Length == 0) return;
        var dp = new DataPackage();
        dp.SetText(text ?? "");
        try { Clipboard.SetContent(dp); App.ShowToast(App.GetString("Common_Toast_Copied")); }
        catch { App.ShowToast(App.GetString("Common_Toast_CopyFail"), ToastTone.Error); }
    }

    private void OpenWebsite(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        var target = url.Trim();
        if (!target.Contains("://")) target = "https://" + target;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true }); }
        catch { }
    }

    private async void FlashTextBox(TextBox tb)
    {

        if (_flashCtsMap.TryGetValue(tb, out var prev)) { prev.Cancel(); prev.Dispose(); }
        var cts = new System.Threading.CancellationTokenSource();
        _flashCtsMap[tb] = cts;

        var orig = _flashOriginalBgs.TryGetValue(tb, out var existing) ? existing : tb.Background;
        _flashOriginalBgs[tb] = orig;
        var dgc = ((SolidColorBrush)App.GetBrush("AppDangerTextBrush")).Color;
        tb.Background = new SolidColorBrush(Color.FromArgb(0x33, dgc.R, dgc.G, dgc.B));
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

    private Border CreateUncategorizedCard()
    {
        var card = new Border
        {
            CornerRadius = new CornerRadius(12),
            Background = App.GetBrush("AppSurfaceOverlayBrush"),
            BorderBrush = new SolidColorBrush(App.GetBrush("AppBorderBrush").Color),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16, 12, 16, 12),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top
        };




        card.IsTabStop = true;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(card, App.GetString("Memo_Group_Uncategorized"));
        card.KeyDown += (_, e) =>
        {
            if (e.Key is not (Windows.System.VirtualKey.Enter or Windows.System.VirtualKey.Space)) return;
            e.Handled = true;
            OnCardHeaderClick(card);
        };

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto, MinHeight = 28 });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var titleGrid = new Grid { MinHeight = 28 };
        titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titleText = new TextBlock
        {
            Text = App.GetString("Memo_Group_Uncategorized"),
            FontSize = 14,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            Foreground = App.GetBrush("AppTextPrimaryBrush"),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetColumn(titleText, 0);
        titleGrid.Children.Add(titleText);

        var capsule = BuildGroupCapsule(card);
        Grid.SetColumn(capsule, 2);
        titleGrid.Children.Add(capsule);
        Grid.SetRow(titleGrid, 0);

        var body = new Grid();
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var divider = new Border
        {
            Height = 1,
            Background = App.GetBrush("AppBorderBrush"),
            Margin = new Thickness(0, 8, 0, 0),
            Opacity = 0.3
        };
        Grid.SetRow(divider, 0);
        var contentHost = new Grid();
        Grid.SetRow(contentHost, 1);
        var contentPanel = new StackPanel
        {
            Margin = new Thickness(0, 8, 0, 0),
            Spacing = 8
        };
        contentHost.Children.Add(contentPanel);
        body.Children.Add(divider);
        body.Children.Add(contentHost);
        Grid.SetRow(body, 1);

        grid.Children.Add(titleGrid);
        grid.Children.Add(body);
        card.Child = grid;
        AttachHeaderClick(card);
        return card;
    }


    private void AttachHeaderClick(Border card)
    {
        bool armed = false;
        bool moved = false;
        Point pressPoint = default;
        var pressWatch = new System.Diagnostics.Stopwatch();
        card.PointerPressed += (s, e) =>
        {
            if (App.IsDescendantOfButton(e.OriginalSource as Microsoft.UI.Xaml.DependencyObject)) return;
            if (IsPressOnChildEntry(e.OriginalSource as Microsoft.UI.Xaml.DependencyObject, card)) return;
            var pt = e.GetCurrentPoint(card);
            if (pt.Properties.IsRightButtonPressed || !pt.Properties.IsLeftButtonPressed) return;
            pressPoint = pt.Position;
            armed = true; moved = false; _pressArmedCard = card;
            pressWatch.Restart();
        };
        card.PointerMoved += (s, e) =>
        {
            if (!armed) return;
            var pt = e.GetCurrentPoint(card);
            if (CardGesturePolicy.ExceedsMoveTolerance(pt.Position.X - pressPoint.X, pt.Position.Y - pressPoint.Y))
            { armed = false; moved = true; }
        };
        card.PointerReleased += (s, e) =>
        {
            if (armed && CardGesturePolicy.IsClick(pressWatch.ElapsedMilliseconds, moved) && IsInHeaderHotZone(card, pressPoint))
                OnCardHeaderClick(card);
            armed = false; moved = false; pressWatch.Stop(); _pressArmedCard = null;
        };
        card.PointerExited += (s, e) => { armed = false; _pressArmedCard = null; };
        card.PointerCanceled += (s, e) => { armed = false; moved = false; _pressArmedCard = null; };
        card.PointerCaptureLost += (s, e) => { armed = false; moved = false; _pressArmedCard = null; };
    }

    private void SyncUncategorizedCard(int entranceIndex = -1)
    {
        bool hasGroups = false;
        foreach (var child in GroupsContainer.Children)
        {
            if (child is Border b && _groupNameTexts.ContainsKey(b))
            {
                hasGroups = true;
                break;
            }
        }

        if (hasGroups && _standaloneEntries.Count > 0 && _uncategorizedCard == null)
        {
            _uncategorizedCard = CreateUncategorizedCard();
            GroupsContainer.Children.Add(_uncategorizedCard);


            InitializeGroupCollapsed(_uncategorizedCard, expandNew: _initialLoadCompleted);


            if (entranceIndex >= 0) App.PlayCardEntrance(_uncategorizedCard, Math.Min(entranceIndex, 9));
        }

        if (_uncategorizedCard != null)
        {
            var stack = EntryStackOf(_uncategorizedCard);
            int countInCard = stack?.Children.Count ?? 0;

            if (!hasGroups || (_standaloneEntries.Count == 0 && countInCard == 0))
            {
                if (stack != null)
                {
                    var toRestore = new List<UIElement>();
                    foreach (var child in stack.Children) toRestore.Add(child);
                    stack.Children.Clear();
                    int idx = GroupsContainer.Children.IndexOf(_uncategorizedCard);
                    GroupsContainer.Children.Remove(_uncategorizedCard);
                    foreach (var entry in toRestore)
                    {
                        if (entry is Border eb)
                        {
                            eb.Margin = new Thickness(0);
                            _standaloneEntries.Add(eb);
                        }
                        GroupsContainer.Children.Insert(idx++, entry);
                    }
                }
                else
                {
                    GroupsContainer.Children.Remove(_uncategorizedCard);
                }
                _groupArrows.Remove(_uncategorizedCard);
                _groupCountTexts.Remove(_uncategorizedCard);

                _uncategorizedCard = null!;
            }
            else if (_standaloneEntries.Count > 0 && stack != null)
            {




                int insertPos = 0;
                if (RegionPinnedEntryCard(stack) is Border stackPinned)
                    insertPos = stack.Children.IndexOf(stackPinned) + 1;
                for (int i = _standaloneEntries.Count - 1; i >= 0; i--)
                {
                    var entry = _standaloneEntries[i];
                    GroupsContainer.Children.Remove(entry);
                    entry.Margin = new Thickness(0);


                    stack.Children.Insert(insertPos, entry);
                    _standaloneEntries.RemoveAt(i);
                }
                UpdateGroupCount(_uncategorizedCard);
            }
        }
    }

    private string GetSelectedIconKey()
    {
        if (string.IsNullOrEmpty(_selectedIcon))
            return GetRandomIconKey();
        return IconData.GroupIconMap.TryGetValue(_selectedIcon, out var key) ? key : GetRandomIconKey();
    }

    private string GetRandomIconKey() => $"Group{_iconRandom.Next(1, IconData.GroupIconCount + 1):D2}";

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        if (_confirming) return; _confirming = true;
        if (string.IsNullOrWhiteSpace(GroupNameTextBox.Text)) { _confirming = false; FlashTextBox(GroupNameTextBox); return; }
        string gn = GroupNameTextBox.Text.Trim(); string ik = GetSelectedIconKey();
        var nc = CreateGroupCard(gn, ik);

        var newGroup = new MemoGroup { Name = gn, IconKey = ik, CreatedAt = DateTime.Now };
        App.Store?.Database.MemoGroups.Add(newGroup);
        _groupIds[nc] = newGroup.Id;
        _groupCreatedAt[nc] = newGroup.CreatedAt;

        var toMove = new List<Border>();
        foreach (var child in UngroupedEntriesPanel.Children)
        {
            if (child is CheckBox cb && cb.IsChecked == true && cb.Tag is Border entry)
            {
                toMove.Add(entry);
            }
        }


        for (int mi = toMove.Count - 1; mi >= 0; mi--)
        {
            var entry = toMove[mi];

            if (_uncategorizedCard != null && EntryStackOf(_uncategorizedCard) is { } usp && usp.Children.Contains(entry))
                usp.Children.Remove(entry);
            else
                GroupsContainer.Children.Remove(entry);
            StripEntryPersonalMarks(entry);
            _standaloneEntries.Remove(entry);
            _entriesInGroup.Add(entry);

            if (_entryIds.TryGetValue(entry, out var mvId)) { var me = FindEntry(mvId); if (me != null) me.GroupId = newGroup.Id; }
            if (EntryStackOf(nc) is { } entryStack)
            {
                entryStack.Children.Insert(PinnedFirstInsertIndex(entryStack, entry), entry);
                if (EmptyHintOf(nc) is { } emptyHint)
                    emptyHint.Visibility = Visibility.Collapsed;
                UpdateGroupCount(nc);
            }
        }


        int insertIndex = (_pinnedGroupCard != null && GroupsContainer.Children.Contains(_pinnedGroupCard))
            ? GroupsContainer.Children.IndexOf(_pinnedGroupCard) + 1 : 0;
        if (_uncategorizedCard != null && GroupsContainer.Children.Contains(_uncategorizedCard))
        {
            int uncatIdx = GroupsContainer.Children.IndexOf(_uncategorizedCard);
            if (insertIndex > uncatIdx) insertIndex = uncatIdx;
        }
        GroupsContainer.Children.Insert(insertIndex, nc);
        InitializeGroupCollapsed(nc, expandNew: true);
        App.PlayCardEntrance(nc);
        HintText.Visibility = Visibility.Collapsed;


        bool hadPendingMove = _pendingMoveEntry != null;
        if (_pendingMoveEntry != null)
        {

            if (_uncategorizedCard != null && EntryStackOf(_uncategorizedCard) is { } usp2 && usp2.Children.Contains(_pendingMoveEntry))
                usp2.Children.Remove(_pendingMoveEntry);
            else
                GroupsContainer.Children.Remove(_pendingMoveEntry);
            StripEntryPersonalMarks(_pendingMoveEntry);
            _standaloneEntries.Remove(_pendingMoveEntry);
            _entriesInGroup.Add(_pendingMoveEntry);

            if (_entryIds.TryGetValue(_pendingMoveEntry, out var pmId)) { var me = FindEntry(pmId); if (me != null) me.GroupId = newGroup.Id; }
            if (EntryStackOf(nc) is { } entryStack)
            {
                entryStack.Children.Insert(PinnedFirstInsertIndex(entryStack, _pendingMoveEntry), _pendingMoveEntry);
                if (EmptyHintOf(nc) is { } emptyHint)
                    emptyHint.Visibility = Visibility.Collapsed;
                UpdateGroupCount(nc);
                SetGroupCollapsed(nc, false, animate: false);
            }
            _pendingMoveEntry = null!;
        }

        SyncUncategorizedCard();
        PersistAll();
        ApplyCardFilters();


        bool groupHiddenByWorkspace = !string.IsNullOrEmpty(App.CurrentWorkspaceId)
            && toMove.Count == 0 && !hadPendingMove;
        App.ShowToast(App.GetString(groupHiddenByWorkspace ? "Memo_Toast_Group_Hidden" : "Common_Toast_Created"));
        var sb = new Storyboard(); var sx = new DoubleAnimation { To = 0.95, Duration = TimeSpan.FromMilliseconds(100) }; Storyboard.SetTarget(sx, ConfirmButtonTransform); Storyboard.SetTargetProperty(sx, "ScaleX"); sb.Children.Add(sx);
        var sy = new DoubleAnimation { To = 0.95, Duration = TimeSpan.FromMilliseconds(100) }; Storyboard.SetTarget(sy, ConfirmButtonTransform); Storyboard.SetTargetProperty(sy, "ScaleY"); sb.Children.Add(sy);
        sb.Completed += (s, ev) => { var sb2 = new Storyboard(); var sx2 = new DoubleAnimation { To = 1.0, Duration = TimeSpan.FromMilliseconds(200) }; Storyboard.SetTarget(sx2, ConfirmButtonTransform); Storyboard.SetTargetProperty(sx2, "ScaleX"); sb2.Children.Add(sx2); var sy2 = new DoubleAnimation { To = 1.0, Duration = TimeSpan.FromMilliseconds(200) }; Storyboard.SetTarget(sy2, ConfirmButtonTransform); Storyboard.SetTargetProperty(sy2, "ScaleY"); sb2.Children.Add(sy2); sb2.Completed += (s2, e2) => CloseNewGroupDialog(); sb2.Begin(); };
        sb.Begin();
    }



    private static readonly IReadOnlyList<string> EntryTypeLabels = MemoEntryTypes.All;

    private static IReadOnlyDictionary<string, string[]> EntryTypeFieldLabels => MemoEntryTypes.FieldLabels;
    private const int MaxCustomInfoCount = 5;
    private int _customInfoCount = 1;




    private void ApplyEntryFormLayoutWithRetry(string type)
    {
        for (int attempt = 0; ; attempt++)
        {
            try { ApplyEntryFormLayout(type); return; }
            catch (Exception) when (attempt < 2) { }
        }
    }

    private void MoveTotpSectionTo(Panel host)
    {





        if (TotpSection.Parent is Panel prev && !ReferenceEquals(prev, host))
            prev.Children.Remove(TotpSection);
        if (!ReferenceEquals(EntryFormScrollRoot, host)) EntryFormScrollRoot.Children.Remove(TotpSection);
        if (!ReferenceEquals(FormField3Section, host)) FormField3Section.Children.Remove(TotpSection);
        if (!ReferenceEquals(FormField4Section, host)) FormField4Section.Children.Remove(TotpSection);
        Grid.SetRow(TotpSection, 2);
        if (host.Children.Contains(TotpSection)) return;
        host.Children.Add(TotpSection);
    }

    private static void AddChildWithRetry(Panel panel, UIElement child)
    {
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                if (panel.Children.Contains(child)) return;
                panel.Children.Add(child);
                return;
            }
            catch (Exception) when (attempt < 2) { }
        }
    }

    private void ApplyEntryFormLayout(string type)
    {
        FormField2Label.Text = ""; FormField3Label.Text = ""; FormField4Label.Text = ""; FormField5Label.Text = ""; FormField6Label.Text = ""; FormField7Label.Text = "";
        TotpLabel.Text = App.GetString("Totp_Label");
        TotpTextBox.PlaceholderText = App.GetString("Totp_Placeholder");
        FormField2TextBox.PlaceholderText = ""; FormField3TextBox.PlaceholderText = ""; FormField4TextBox.PlaceholderText = ""; FormField5TextBox.PlaceholderText = ""; FormField6TextBox.PlaceholderText = ""; FormField7TextBox.PlaceholderText = "";
        FormField2TextBox.Text = ""; FormField3TextBox.Text = ""; FormField4TextBox.Text = ""; FormField5TextBox.Text = ""; FormField6TextBox.Text = ""; FormField7TextBox.Text = "";
        FormField2Section.Visibility = Visibility.Collapsed; FormField3Section.Visibility = Visibility.Collapsed;
        FormField4Section.Visibility = Visibility.Collapsed; FormField5Section.Visibility = Visibility.Collapsed;
        FormField6Section.Visibility = Visibility.Collapsed; FormField7Section.Visibility = Visibility.Collapsed;
        EntryNameTextBox.Text = "";
        TotpTextBox.Text = ""; TotpStatus.Text = ""; TotpStatus.Visibility = Visibility.Collapsed;
        UpdateGenerateButtons(type);

        FormField4TextBox.AcceptsReturn = false;
        FormField4TextBox.TextWrapping = TextWrapping.NoWrap;
        FormField4TextBox.MaxLength = 500;
        FormField4TextBox.MinHeight = 32;
        FormField4TextBox.MaxHeight = double.PositiveInfinity;
        ScrollViewer.SetVerticalScrollBarVisibility(FormField4TextBox, ScrollBarVisibility.Disabled);
        FormField4Hint.Text = "";
        FormField4Hint.Visibility = Visibility.Collapsed;
        switch (type)
        {
            case "邮箱":
                FormField2Label.Text = App.GetString("Memo_Field_EmailAddr"); FormField2TextBox.PlaceholderText = App.GetString("Memo_Field_EmailAddrPh"); FormField2Section.Visibility = Visibility.Visible;
                FormField3Label.Text = App.GetString("Memo_Field_EmailPwd"); FormField3TextBox.PlaceholderText = App.GetString("Memo_Field_EmailPwdPh"); FormField3Section.Visibility = Visibility.Visible;
                FormField4Label.Text = App.GetString("Memo_Field_Note"); FormField4TextBox.PlaceholderText = App.GetString("Memo_Field_NotePh"); FormField4Section.Visibility = Visibility.Visible;
                break;
            case "账户":
                FormField2Label.Text = App.GetString("Memo_Field_Account"); FormField2TextBox.PlaceholderText = App.GetString("Memo_Field_AccountPh"); FormField2Section.Visibility = Visibility.Visible;
                FormField3Label.Text = App.GetString("Memo_Field_Password"); FormField3TextBox.PlaceholderText = App.GetString("Memo_Field_PasswordPh"); FormField3Section.Visibility = Visibility.Visible;
                FormField4Label.Text = App.GetString("Memo_Field_Website"); FormField4TextBox.PlaceholderText = App.GetString("Memo_Field_WebsitePh"); FormField4Section.Visibility = Visibility.Visible;
                FormField5Label.Text = App.GetString("Memo_Field_Note"); FormField5TextBox.PlaceholderText = App.GetString("Memo_Field_NotePh"); FormField5Section.Visibility = Visibility.Visible;
                break;
            case "API Key":
                FormField2Label.Text = App.GetString("Memo_Type_ApiKey"); FormField2TextBox.PlaceholderText = App.GetString("Memo_Field_ApiKeyPh"); FormField2Section.Visibility = Visibility.Visible;
                FormField3Label.Text = App.GetString("Memo_Field_Url"); FormField3TextBox.PlaceholderText = App.GetString("Memo_Field_UrlPh"); FormField3Section.Visibility = Visibility.Visible;
                FormField5Label.Text = App.GetString("Memo_Field_Note"); FormField5TextBox.PlaceholderText = App.GetString("Memo_Field_NotePh"); FormField5Section.Visibility = Visibility.Visible;
                break;
            case "网站":
                FormField2Label.Text = App.GetString("Memo_Field_Website"); FormField2TextBox.PlaceholderText = App.GetString("Memo_Field_WebsitePh"); FormField2Section.Visibility = Visibility.Visible;
                FormField3Label.Text = App.GetString("Memo_Field_Account"); FormField3TextBox.PlaceholderText = App.GetString("Memo_Field_AccountPh"); FormField3Section.Visibility = Visibility.Visible;
                FormField4Label.Text = App.GetString("Memo_Field_Password"); FormField4TextBox.PlaceholderText = App.GetString("Memo_Field_PasswordPh"); FormField4Section.Visibility = Visibility.Visible;
                FormField5Label.Text = App.GetString("Memo_Field_Note"); FormField5TextBox.PlaceholderText = App.GetString("Memo_Field_NotePh"); FormField5Section.Visibility = Visibility.Visible;
                break;
            case "银行卡":
                FormField2Label.Text = App.GetString("Memo_Field_CardNumber"); FormField2TextBox.PlaceholderText = App.GetString("Memo_Field_CardNumberPh"); FormField2Section.Visibility = Visibility.Visible;
                FormField3Label.Text = App.GetString("Memo_Field_CardHolder"); FormField3TextBox.PlaceholderText = App.GetString("Memo_Field_CardHolderPh"); FormField3Section.Visibility = Visibility.Visible;
                FormField4Label.Text = App.GetString("Memo_Field_Expiry"); FormField4TextBox.PlaceholderText = App.GetString("Memo_Field_ExpiryPh"); FormField4Section.Visibility = Visibility.Visible;
                FormField5Label.Text = App.GetString("Memo_Field_Cvv"); FormField5TextBox.PlaceholderText = App.GetString("Memo_Field_CvvPh"); FormField5Section.Visibility = Visibility.Visible;
                FormField6Label.Text = App.GetString("Memo_Field_Password"); FormField6TextBox.PlaceholderText = App.GetString("Memo_Field_PasswordPh"); FormField6Section.Visibility = Visibility.Visible;
                FormField7Label.Text = App.GetString("Memo_Field_Note"); FormField7TextBox.PlaceholderText = App.GetString("Memo_Field_NotePh"); FormField7Section.Visibility = Visibility.Visible;
                break;
            case "WiFi":
                FormField2Label.Text = App.GetString("Memo_Field_Ssid"); FormField2TextBox.PlaceholderText = App.GetString("Memo_Field_SsidPh"); FormField2Section.Visibility = Visibility.Visible;
                FormField3Label.Text = App.GetString("Memo_Field_Password"); FormField3TextBox.PlaceholderText = App.GetString("Memo_Field_PasswordPh"); FormField3Section.Visibility = Visibility.Visible;
                FormField4Label.Text = App.GetString("Memo_Field_Note"); FormField4TextBox.PlaceholderText = App.GetString("Memo_Field_NotePh"); FormField4Section.Visibility = Visibility.Visible;
                break;
            case "证件":
                FormField2Label.Text = App.GetString("Memo_Field_IdNumber"); FormField2TextBox.PlaceholderText = App.GetString("Memo_Field_IdNumberPh"); FormField2Section.Visibility = Visibility.Visible;
                FormField3Label.Text = App.GetString("Memo_Field_FullName"); FormField3TextBox.PlaceholderText = App.GetString("Memo_Field_FullNamePh"); FormField3Section.Visibility = Visibility.Visible;
                FormField4Label.Text = App.GetString("Memo_Field_Issuer"); FormField4TextBox.PlaceholderText = App.GetString("Memo_Field_IssuerPh"); FormField4Section.Visibility = Visibility.Visible;
                FormField5Label.Text = App.GetString("Memo_Field_Expiry"); FormField5TextBox.PlaceholderText = App.GetString("Memo_Field_ExpiryPh"); FormField5Section.Visibility = Visibility.Visible;
                FormField6Label.Text = App.GetString("Memo_Field_Note"); FormField6TextBox.PlaceholderText = App.GetString("Memo_Field_NotePh"); FormField6Section.Visibility = Visibility.Visible;
                break;
        }
        if (type == "自定义") { EntryTypeFormsContainer.Visibility = Visibility.Collapsed; CustomFormContainer.Visibility = Visibility.Visible; LoadEntryIconSelector(); }
        else { EntryTypeFormsContainer.Visibility = Visibility.Visible; CustomFormContainer.Visibility = Visibility.Collapsed; }


        Panel? totpHost = null;
        if (type == "邮箱" || type == "账户" || type == "WiFi") totpHost = FormField3Section;
        else if (type == "网站") totpHost = FormField4Section;
        if (totpHost != null)
        {
            MoveTotpSectionTo(totpHost);
            TotpSection.Visibility = Visibility.Visible;
        }
        else
        {
            TotpSection.Visibility = Visibility.Collapsed;
        }
        UpdateNewEntryConfirmState();
    }





    private TextBox? _genTargetSlot;
    private string _genMode = "password";
    private int _genTokenBytes = 32;
    private string _genPreview = "";

    private void UpdateGenerateButtons(string type)
    {



        GenerateBtn2.Visibility = GenerateBtn3.Visibility = GenerateBtn4.Visibility =
            GenerateBtn5.Visibility = GenerateBtn6.Visibility = GenerateBtn7.Visibility = Visibility.Collapsed;
        if (!EntryTypeFieldLabels.TryGetValue(type, out var labels)) return;
        foreach (var label in labels)
        {
            var slot = FieldSlotFor(type, label);
            if (slot == null) continue;
            var btn = slot.Name switch
            {
                "FormField2TextBox" => GenerateBtn2,
                "FormField3TextBox" => GenerateBtn3,
                "FormField4TextBox" => GenerateBtn4,
                "FormField5TextBox" => GenerateBtn5,
                "FormField6TextBox" => GenerateBtn6,
                _ => GenerateBtn7
            };
            btn.Visibility = label.Contains("密码") ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void GenerateBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string n }) return;
        var slot = n switch
        {
            "2" => FormField2TextBox, "3" => FormField3TextBox, "4" => FormField4TextBox,
            "5" => FormField5TextBox, "6" => FormField6TextBox, _ => FormField7TextBox
        };
        OpenGenerateDialog(slot);
    }


    private void OpenGenerateDialog(TextBox slot)
    {
        _genTargetSlot = slot;
        _genTokenBytes = 32;
        GenTitle.Text = App.GetString("Gen_Title");
        GenModePassword.Content = App.GetString("Gen_Mode_Password");
        GenModeUuid.Content = App.GetString("Gen_Mode_Uuid");
        GenModeToken.Content = App.GetString("Gen_Mode_Token");
        GenLengthLabel.Text = App.GetString("Gen_Length");
        GenChkUpper.Content = App.GetString("Gen_CharUpper");
        GenChkLower.Content = App.GetString("Gen_CharLower");
        GenChkDigits.Content = App.GetString("Gen_CharDigits");
        GenChkSymbols.Content = App.GetString("Gen_CharSymbols");
        GenChkExcludeAmb.Content = App.GetString("Gen_ExcludeAmbiguous");
        GenRegenerate.Content = App.GetString("Gen_Regenerate");
        GenTokenHint.Text = App.GetString("Gen_TokenHint");
        GenTokenChk16.Content = "16 B"; GenTokenChk32.Content = "32 B"; GenTokenChk48.Content = "48 B";
        GenTokenChk16.IsChecked = false; GenTokenChk48.IsChecked = false; GenTokenChk32.IsChecked = true;
        GenCancelText.Text = App.GetString("Common_Button_Cancel");
        GenFillText.Text = App.GetString("Gen_Fill");
        GenChkUpper.IsChecked = true; GenChkLower.IsChecked = true; GenChkDigits.IsChecked = true;
        GenChkSymbols.IsChecked = true; GenChkExcludeAmb.IsChecked = true;
        GenLengthSlider.Value = 16;
        GenerateHideAnimation.Completed -= OnGenerateHideCompleted;
        GenerateHideAnimation.Completed += OnGenerateHideCompleted;
        SetGenMode("password");
        GenerateHideAnimation.Stop();
        GenerateShowAnimation.Stop();
        GenerateDialogTransform.ScaleX = 0.94; GenerateDialogTransform.ScaleY = 0.94; GenerateDialogTransform.TranslateY = 24;
        GenerateDialog.Opacity = 0; GenerateScrim.Opacity = 0;
        GenerateOverlay.Visibility = Visibility.Visible; DialogUi.RegisterDialogClamp(MemoRoot, _dialogMap, GenerateOverlay, GenerateDialog, _dialogWidthFit);
        DialogDepth.VeilShow();
        GenerateShowAnimation.Begin();
    }

    private void SetGenMode(string mode)
    {
        _genMode = mode;
        Style On(string key) => (Style)Application.Current.Resources[key];

        GenModePassword.Style = On(mode == "password" ? "NovaraPrimaryButtonStyle" : "NovaraOutlineButtonStyle");
        GenModeUuid.Style = On(mode == "uuid" ? "NovaraPrimaryButtonStyle" : "NovaraOutlineButtonStyle");
        GenModeToken.Style = On(mode == "token" ? "NovaraPrimaryButtonStyle" : "NovaraOutlineButtonStyle");
        GenModePassword.Opacity = mode == "password" ? 1 : 0.6;
        GenModeUuid.Opacity = mode == "uuid" ? 1 : 0.6;
        GenModeToken.Opacity = mode == "token" ? 1 : 0.6;
        GenPasswordParams.Visibility = mode == "password" ? Visibility.Visible : Visibility.Collapsed;
        GenTokenParams.Visibility = mode == "token" ? Visibility.Visible : Visibility.Collapsed;


        foreach (var b in new[] { GenModePassword, GenModeUuid, GenModeToken })
            Microsoft.UI.Xaml.VisualStateManager.GoToState(b, "Normal", false);
        Regenerate();
    }

    private void Regenerate()
    {
        try
        {
            _genPreview = _genMode switch
            {
                "uuid" => SecretGenerator.GenerateUuid(),
                "token" => SecretGenerator.GenerateToken(_genTokenBytes),
                _ => SecretGenerator.GeneratePassword(new Novara.Services.PasswordOptions(
                    (int)GenLengthSlider.Value,
                    GenChkUpper.IsChecked == true, GenChkLower.IsChecked == true,
                    GenChkDigits.IsChecked == true, GenChkSymbols.IsChecked == true,
                    GenChkExcludeAmb.IsChecked == true))
            };
        }
        catch (ArgumentException) { _genPreview = ""; }
        GenPreviewText.Text = _genPreview;
        GenFillText.Opacity = _genPreview.Length > 0 ? 1.0 : 0.4;
        if (_genMode == "password")
        {
            GenLengthValue.Text = ((int)GenLengthSlider.Value).ToString();
            var bits = (int)Math.Round(Novara.Services.SecretGenerator.EntropyBits(new Novara.Services.PasswordOptions(
                (int)GenLengthSlider.Value,
                GenChkUpper.IsChecked == true, GenChkLower.IsChecked == true,
                GenChkDigits.IsChecked == true, GenChkSymbols.IsChecked == true,
                GenChkExcludeAmb.IsChecked == true)));
            GenEntropyText.Text = string.Format(App.GetString("Gen_Entropy"), bits);
        }
    }

    private void GenModePassword_Click(object sender, RoutedEventArgs e) => SetGenMode("password");
    private void GenModeUuid_Click(object sender, RoutedEventArgs e) => SetGenMode("uuid");
    private void GenModeToken_Click(object sender, RoutedEventArgs e) => SetGenMode("token");
    private void GenChk_Changed(object sender, RoutedEventArgs e) { if (GenerateOverlay.Visibility == Visibility.Visible) Regenerate(); }
    private void GenLengthSlider_ValueChanged(object sender, RoutedEventArgs e) { if (GenerateOverlay.Visibility == Visibility.Visible) Regenerate(); }
    private void GenTokenChk_Click(object sender, RoutedEventArgs e)
    {


        if (sender is CheckBox cb && cb.Tag is string t && int.TryParse(t, out var n))
        {
            bool repeat = _genTokenBytes == n;
            GenTokenChk16.IsChecked = n == 16;
            GenTokenChk32.IsChecked = n == 32;
            GenTokenChk48.IsChecked = n == 48;
            _genTokenBytes = n;
            if (!repeat) Regenerate();
        }
    }
    private void GenRegenerate_Click(object sender, RoutedEventArgs e) => Regenerate();

    private void GenFill_Click(object sender, RoutedEventArgs e)
    {
        if (_genTargetSlot != null && _genPreview.Length > 0)
            _genTargetSlot.Text = _genPreview;
        CloseGenerateDialog();
    }

    private void GenCancel_Click(object sender, RoutedEventArgs e) => CloseGenerateDialog();
    private void GenClose_Click(object sender, RoutedEventArgs e) => CloseGenerateDialog();
    private void GenerateScrim_Tapped(object sender, TappedRoutedEventArgs e)
    { if (ReferenceEquals(e.OriginalSource, GenerateScrim)) CloseGenerateDialog(); }

    private void CloseGenerateDialog()
    {
        GenerateHideAnimation.Completed -= OnGenerateHideCompleted;
        GenerateHideAnimation.Completed += OnGenerateHideCompleted;
        DialogDepth.VeilHide();
        GenerateHideAnimation.Begin();
    }

    private void OnGenerateHideCompleted(object? sender, object e)
    {
        GenerateOverlay.Visibility = Visibility.Collapsed;
        _genTargetSlot = null;
    }











    private sealed class TotpRowRef
    {
        public TotpRowRef(FrameworkElement root, TextBlock code, TextBlock seconds, ScaleTransform fillScale,
            byte[] key, string algorithm, int digits, int period)
        { Root = root; Code = code; Seconds = seconds; FillScale = fillScale; Key = key; Algorithm = algorithm; Digits = digits; Period = period; }
        public FrameworkElement Root; public TextBlock Code; public TextBlock Seconds; public ScaleTransform FillScale;
        public byte[] Key; public string Algorithm; public int Digits; public int Period;
        public int DetachedTicks;
        public Storyboard? FillAnim;
    }
    private readonly List<TotpRowRef> _totpRows = new();
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _totpTimer;

    private void TotpTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateNewEntryConfirmState();
        var v = TotpTextBox.Text.Trim();
        if (string.IsNullOrEmpty(v)) { TotpStatus.Visibility = Visibility.Collapsed; return; }
        if (TotpService.TryParse(v, out var cfg))
        {
            var summary = string.IsNullOrEmpty(cfg.Issuer)
                ? $"{cfg.Algorithm} · {cfg.Digits}d/{cfg.Period}s"
                : $"{cfg.Issuer} · {cfg.Algorithm} · {cfg.Digits}d/{cfg.Period}s";
            TotpStatus.Text = string.Format(App.GetString("Totp_Ok"), summary);
            TotpStatus.Foreground = App.GetBrush("AppPrimaryButtonBrush");
        }
        else
        {
            TotpStatus.Text = App.GetString("Totp_Bad");
            TotpStatus.Foreground = App.GetBrush("AppDangerTextBrush");
        }
        TotpStatus.Visibility = Visibility.Visible;
    }

    private void BuildEntryFieldRows(StackPanel fieldsPanel, List<(string label, string value, bool canCopy)> fields, List<TextBlock> maskedTexts)
    {
        fieldsPanel.Children.Clear();
        maskedTexts.Clear();
        foreach (var (label, value, canCopy) in fields)
        {
            if (IsHiddenModelField(label)) continue;
            if (label == "TOTP") { fieldsPanel.Children.Add(BuildTotpRow(value)); continue; }
            var row = new Grid { ColumnSpacing = 8 }; row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.Children.Add(new TextBlock { Text = FieldLabelText(label), FontSize = 12, Foreground = App.GetBrush("AppTextSecondaryBrush"), VerticalAlignment = VerticalAlignment.Center });
            var recess = new Border { Background = App.GetBrush("AppSurfaceBrush"), CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 6, 10, 6) }; Grid.SetColumn(recess, 1);
            var innerGrid = new Grid { MinHeight = 24 }; innerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); innerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bool maskedField = IsMaskedLabel(label) && !string.IsNullOrWhiteSpace(value);
            var displayValue = value;
            var valueText = new TextBlock { Text = maskedField ? FieldMask : displayValue, FontSize = 12, CharacterSpacing = maskedField ? 150 : App.GetCharacterSpacing(displayValue, 150), Foreground = App.GetBrush("AppTextPrimaryBrush"), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            if (maskedField)
            {
                valueText.Tag = value;
                var tapSurface = new Border { Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)), Child = valueText };
                tapSurface.Tapped += (_, _) =>
                {
                    if (valueText.Tag is not string original) return;
                    valueText.Text = original;
                    valueText.CharacterSpacing = App.GetCharacterSpacing(original, 150);
                };
                maskedTexts.Add(valueText);
                innerGrid.Children.Add(tapSurface);
            }
            else innerGrid.Children.Add(valueText);
            if (canCopy) { var cb = new Button { Width = 24, Height = 24, Style = (Style)Application.Current.Resources["NovaraIconButtonStyle"], Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)), BorderThickness = new Thickness(0), Padding = new Thickness(4), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0), Tag = value, IsTabStop = false, Content = new Viewbox { Width = 12, Height = 12, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform, Child = new PathIcon { Data = App.CreateGeometry(IconData.Copy), Foreground = App.GetBrush("IconForegroundBrush") } } }; cb.Click += CopyToClipboardButton_Click; Grid.SetColumn(cb, 1); innerGrid.Children.Add(cb); }
            recess.Child = innerGrid; row.Children.Add(recess); fieldsPanel.Children.Add(row);
        }
    }

    private FrameworkElement BuildTotpRow(string storedValue)
    {
        var row = new Grid { ColumnSpacing = 8 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.Children.Add(new TextBlock { Text = App.GetString("Totp_Label"), FontSize = 12, Foreground = App.GetBrush("AppTextSecondaryBrush"), VerticalAlignment = VerticalAlignment.Center });

        var recess = new Border { Background = App.GetBrush("AppSurfaceBrush"), CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 6, 10, 6) };
        Grid.SetColumn(recess, 1);

        var inner = new Grid { MinHeight = 26 };
        inner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        inner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int i = 0; i < 3; i++) inner.ColumnDefinitions.Add(new ColumnDefinition { Width = i == 0 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });

        if (TotpService.TryParse(storedValue, out var cfg))
        {
            var nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var code = new TextBlock { Text = TotpService.ComputeCode(cfg, nowUnix), FontSize = 16, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = App.GetBrush("AppTextPrimaryBrush"), VerticalAlignment = VerticalAlignment.Center, CharacterSpacing = 200 };
            var seconds = new TextBlock { Text = TotpService.RemainingSeconds(cfg.Period, nowUnix) + "s", FontSize = 11, Foreground = App.GetBrush("AppTextSecondaryBrush"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
            var cb = new Button { Width = 24, Height = 24, Style = (Style)Application.Current.Resources["NovaraIconButtonStyle"], Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)), BorderThickness = new Thickness(0), Padding = new Thickness(4), VerticalAlignment = VerticalAlignment.Center, IsTabStop = false, Content = new Viewbox { Width = 12, Height = 12, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform, Child = new PathIcon { Data = App.CreateGeometry(IconData.Copy), Foreground = App.GetBrush("IconForegroundBrush") } } };
            cb.Click += (_, _) => { var dp = new DataPackage(); dp.SetText(TotpService.ComputeCode(cfg)); try { Clipboard.SetContent(dp); App.ShowToast(App.GetString("Common_Toast_Copied")); } catch { App.ShowToast(App.GetString("Common_Toast_CopyFail"), ToastTone.Error); } };
            Grid.SetColumn(code, 0); Grid.SetColumn(seconds, 1); Grid.SetColumn(cb, 2);
            inner.Children.Add(code); inner.Children.Add(seconds); inner.Children.Add(cb);





            int remain0 = TotpService.RemainingSeconds(cfg.Period, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            var fillScale = new ScaleTransform { ScaleX = Math.Clamp((double)remain0 / cfg.Period, 0, 1) };
            var fillBorder = new Border { Background = App.GetBrush("AppPrimaryButtonBrush"), CornerRadius = new CornerRadius(1.5), RenderTransform = fillScale, RenderTransformOrigin = new Point(0, 0.5) };
            var barTrack = new Border { Height = 3, CornerRadius = new CornerRadius(1.5), Background = App.GetBrush("AppBorderBrush"), Margin = new Thickness(0, 4, 0, 0), Child = fillBorder };
            Grid.SetRow(barTrack, 1); Grid.SetColumn(barTrack, 0); Grid.SetColumnSpan(barTrack, 3);
            inner.Children.Add(barTrack);
            EnsureTotpTimer();
            _totpRows.Add(new TotpRowRef(row, code, seconds, fillScale, cfg.Key, cfg.Algorithm, cfg.Digits, cfg.Period));
        }
        else
        {





            inner.Children.Add(new TextBlock { Text = App.GetString("Totp_InvalidRender"), FontSize = 12, Foreground = App.GetBrush("AppTextSecondaryBrush"), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
        }
        recess.Child = inner;
        row.Children.Add(recess);
        return row;
    }

    private void EnsureTotpTimer()
    {



        if (_totpTimer == null)
        {
            _totpTimer = DispatcherQueue.CreateTimer();
            _totpTimer.Interval = TimeSpan.FromSeconds(1);
            _totpTimer.Tick += (_, _) => UpdateTotpRows();
        }
        if (!_totpTimer.IsRunning) _totpTimer.Start();
    }

    private void UpdateTotpRows()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        for (int i = _totpRows.Count - 1; i >= 0; i--)
        {
            var r = _totpRows[i];


            if (!TotpRowAttached(r.Root))
            {
                if (++r.DetachedTicks < 2) continue;
                _totpRows.RemoveAt(i); continue;
            }
            r.DetachedTicks = 0;
            var remain = TotpService.RemainingSeconds(r.Period, now);
            r.Code.Text = TotpService.ComputeCode(r.Key, r.Algorithm, now / r.Period, r.Digits);
            r.Seconds.Text = remain + "s";
            double frac = Math.Clamp((double)remain / r.Period, 0, 1);
            if (remain >= r.Period) SetTotpFill(r, frac);
            else if (App.IsAnimationsEnabled) SlideTotpFill(r, frac);
            else SetTotpFill(r, frac);
        }
    }

    private static void SetTotpFill(TotpRowRef r, double frac)
    {
        r.FillAnim?.Stop(); r.FillAnim = null;
        r.FillScale.ScaleX = frac;
    }

    private static void SlideTotpFill(TotpRowRef r, double fromFrac)
    {
        r.FillAnim?.Stop();
        var sb = new Storyboard();
        var anim = new DoubleAnimation { From = fromFrac, To = Math.Clamp(fromFrac - 1.0 / r.Period, 0, 1), Duration = TimeSpan.FromSeconds(1) };
        Storyboard.SetTarget(anim, r.FillScale);
        Storyboard.SetTargetProperty(anim, "ScaleX");
        sb.Children.Add(anim);
        r.FillAnim = sb;
        sb.Begin();
    }


    private bool TotpRowAttached(Microsoft.UI.Xaml.DependencyObject row)
    {
        var p = (Microsoft.UI.Xaml.DependencyObject?)row;
        for (int guard = 0; p != null && guard < 64; guard++)
        {
            if (ReferenceEquals(p, this)) return true;
            p = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(p);
        }
        return false;
    }

    private TextBox CreateCustomInfoTextBox(int index)
    {
        string ph = index == 0 ? App.GetString("Memo_Entry_InfoLabel") : string.Format(App.GetString("Memo_Entry_InfoN"), index);
        var tb = new TextBox { Style = (Style)Application.Current.Resources["NovaraTextBoxStyle"], MaxLength = 500, PlaceholderText = ph, VerticalAlignment = VerticalAlignment.Center };
        tb.TextChanged += EntryField_TextChanged;
        return tb;
    }

    private void UpdateCustomInfoButtonVisibility() { CustomInfoAddButton.Visibility = (_customInfoCount >= MaxCustomInfoCount) ? Visibility.Collapsed : Visibility.Visible; }




    private void CustomInfoAddButton_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var needed = Math.Max(CustomInfoAddButton.Margin.Left, Math.Ceiling(e.NewSize.Width * 0.01) + 2);
        if (Math.Abs(CustomInfoAddButton.Margin.Left - needed) > 0.5)
            CustomInfoAddButton.Margin = new Thickness(needed, 12, needed, 0);
    }

    private void CustomInfoAddButton_Click(object sender, RoutedEventArgs e)
    {
        if (_customInfoCount >= MaxCustomInfoCount) return;
        var tb = CreateCustomInfoTextBox(_customInfoCount);
        try { AddChildWithRetry(CustomInfoDynamicPanel, tb); }
        catch (Exception ex)
        {

            CrashLogger.LogNote("MemoCustomInfoAdd", ex.Message);
            App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
            return;
        }
        _customInfoCount++; UpdateCustomInfoButtonVisibility();
        var ct = new CompositeTransform(); tb.RenderTransform = ct; var sb = new Storyboard(); ct.ScaleX = 0.96; ct.ScaleY = 0.96; tb.Opacity = 0;
        var sx = new DoubleAnimation { To = 1.0, Duration = TimeSpan.FromMilliseconds(250), EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } }; Storyboard.SetTarget(sx, ct); Storyboard.SetTargetProperty(sx, "ScaleX"); sb.Children.Add(sx);
        var sy = new DoubleAnimation { To = 1.0, Duration = TimeSpan.FromMilliseconds(250), EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } }; Storyboard.SetTarget(sy, ct); Storyboard.SetTargetProperty(sy, "ScaleY"); sb.Children.Add(sy);
        var oa = new DoubleAnimation { To = 1.0, Duration = TimeSpan.FromMilliseconds(200) }; Storyboard.SetTarget(oa, tb); Storyboard.SetTargetProperty(oa, "Opacity"); sb.Children.Add(oa);
        sb.Begin(); tb.Focus(FocusState.Programmatic);
    }

    private void NewEntryConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        if (_confirming) return; _confirming = true;
        bool isEdit = _editingEntryCard != null;
        string type = _selectedEntryType;
        if (string.IsNullOrWhiteSpace(type)) { _confirming = false; return; }

        string name; string keyInfo = ""; var fields = new List<(string, string, bool)>();

        if (type == "自定义")
        {


            bool hasPreservedTotp = _editingEntryCard != null && _editOrigFields.Any(f => f.Item1 == "TOTP");
            name = CustomNameTextBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(name)) { _confirming = false; FlashTextBox(CustomNameTextBox); return; }
            if (string.IsNullOrWhiteSpace(CustomInfoTextBox_0.Text) && !hasPreservedTotp) { _confirming = false; FlashTextBox(CustomInfoTextBox_0); return; }
            if (!string.IsNullOrWhiteSpace(CustomInfoTextBox_0.Text)) fields.Add(("信息", CustomInfoTextBox_0.Text.Trim(), true));
            foreach (var child in CustomInfoDynamicPanel.Children)
                if (child is TextBox tb && !string.IsNullOrWhiteSpace(tb.Text))
                    fields.Add(("信息", tb.Text.Trim(), true));



            var origTotpField = _editOrigFields.FirstOrDefault(f => f.Item1 == "TOTP");
            if (!string.IsNullOrEmpty(origTotpField.Item2) && !fields.Any(f => f.Item1 == "TOTP"))
                fields.Add(("TOTP", origTotpField.Item2, false));
        }
        else
        {
            name = EntryNameTextBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(name)) { _confirming = false; FlashTextBox(EntryNameTextBox); return; }
            switch (type)
            {
                case "邮箱":
                    if (string.IsNullOrWhiteSpace(FormField2TextBox.Text)) { _confirming = false; FlashTextBox(FormField2TextBox); return; }
                    fields.Add(("邮箱地址", FormField2TextBox.Text.Trim(), true));
                    if (!string.IsNullOrWhiteSpace(FormField3TextBox.Text)) fields.Add(("邮箱密码", FormField3TextBox.Text.Trim(), true));
                    if (!string.IsNullOrWhiteSpace(FormField4TextBox.Text)) fields.Add(("备注", FormField4TextBox.Text.Trim(), true));
                    break;
                case "账户":
                    if (string.IsNullOrWhiteSpace(FormField2TextBox.Text)) { _confirming = false; FlashTextBox(FormField2TextBox); return; }
                    fields.Add(("账号", FormField2TextBox.Text.Trim(), true));
                    if (!string.IsNullOrWhiteSpace(FormField3TextBox.Text)) fields.Add(("密码", FormField3TextBox.Text.Trim(), true));
                    if (!string.IsNullOrWhiteSpace(FormField4TextBox.Text)) fields.Add(("网址", FormField4TextBox.Text.Trim(), false));
                    if (!string.IsNullOrWhiteSpace(FormField5TextBox.Text)) fields.Add(("备注", FormField5TextBox.Text.Trim(), true));
                    break;
                case "网站":
                    if (string.IsNullOrWhiteSpace(FormField2TextBox.Text)) { _confirming = false; FlashTextBox(FormField2TextBox); return; }
                    fields.Add(("网址", FormField2TextBox.Text.Trim(), true));
                    if (!string.IsNullOrWhiteSpace(FormField3TextBox.Text)) fields.Add(("账号", FormField3TextBox.Text.Trim(), true));
                    if (!string.IsNullOrWhiteSpace(FormField4TextBox.Text)) fields.Add(("密码", FormField4TextBox.Text.Trim(), true));
                    if (!string.IsNullOrWhiteSpace(FormField5TextBox.Text)) fields.Add(("备注", FormField5TextBox.Text.Trim(), true));
                    break;
                case "银行卡":
                    if (string.IsNullOrWhiteSpace(FormField2TextBox.Text)) { _confirming = false; FlashTextBox(FormField2TextBox); return; }
                    fields.Add(("卡号", FormField2TextBox.Text.Trim(), true));
                    if (!string.IsNullOrWhiteSpace(FormField3TextBox.Text)) fields.Add(("持卡人", FormField3TextBox.Text.Trim(), false));
                    if (!string.IsNullOrWhiteSpace(FormField4TextBox.Text)) fields.Add(("有效期", FormField4TextBox.Text.Trim(), false));
                    if (!string.IsNullOrWhiteSpace(FormField5TextBox.Text)) fields.Add(("CVV", FormField5TextBox.Text.Trim(), true));
                    if (!string.IsNullOrWhiteSpace(FormField6TextBox.Text)) fields.Add(("密码", FormField6TextBox.Text.Trim(), true));
                    if (!string.IsNullOrWhiteSpace(FormField7TextBox.Text)) fields.Add(("备注", FormField7TextBox.Text.Trim(), true));
                    break;
                case "WiFi":
                    if (string.IsNullOrWhiteSpace(FormField2TextBox.Text)) { _confirming = false; FlashTextBox(FormField2TextBox); return; }
                    fields.Add(("网络名", FormField2TextBox.Text.Trim(), true));
                    if (!string.IsNullOrWhiteSpace(FormField3TextBox.Text)) fields.Add(("密码", FormField3TextBox.Text.Trim(), true));
                    if (!string.IsNullOrWhiteSpace(FormField4TextBox.Text)) fields.Add(("备注", FormField4TextBox.Text.Trim(), true));
                    break;
                case "证件":
                    if (string.IsNullOrWhiteSpace(FormField2TextBox.Text)) { _confirming = false; FlashTextBox(FormField2TextBox); return; }
                    fields.Add(("证件号", FormField2TextBox.Text.Trim(), true));
                    if (!string.IsNullOrWhiteSpace(FormField3TextBox.Text)) fields.Add(("姓名", FormField3TextBox.Text.Trim(), false));
                    if (!string.IsNullOrWhiteSpace(FormField4TextBox.Text)) fields.Add(("签发机构", FormField4TextBox.Text.Trim(), false));
                    if (!string.IsNullOrWhiteSpace(FormField5TextBox.Text)) fields.Add(("有效期", FormField5TextBox.Text.Trim(), false));
                    if (!string.IsNullOrWhiteSpace(FormField6TextBox.Text)) fields.Add(("备注", FormField6TextBox.Text.Trim(), true));
                    break;
                case "API Key":
                    var apiKeyVal = FormField2TextBox.Text.Trim();
                    if (string.IsNullOrWhiteSpace(apiKeyVal)) { _confirming = false; FlashTextBox(FormField2TextBox); return; }
                    var apiUrlVal = FormField3TextBox.Text.Trim();
                    if (string.IsNullOrWhiteSpace(apiUrlVal)) { _confirming = false; FlashTextBox(FormField3TextBox); return; }
                    fields.Add(("API Key", apiKeyVal, true));
                    fields.Add(("URL", apiUrlVal, true));
                    if (!string.IsNullOrWhiteSpace(FormField5TextBox.Text)) fields.Add(("备注", FormField5TextBox.Text.Trim(), true));
                    break;
            }
        }


        if (isEdit && type == "API Key" && _editingEntryCard != null
            && _entryData.TryGetValue(_editingEntryCard, out var oldEntryData))
        {
            foreach (var f in oldEntryData.fields)
                if (IsHiddenModelField(f.Item1) && !fields.Any(x => x.Item1 == f.Item1))
                    fields.Add(f);
        }





        if (isEdit)
        {
            var templateLabels = MemoEntryTypes.FieldLabelsFor(type);
            foreach (var f in _editOrigFields)
            {
                if (string.IsNullOrEmpty(f.label)) continue;
                if (System.Array.IndexOf(templateLabels, f.label) >= 0) continue;
                if (fields.Any(x => x.Item1 == f.label)) continue;
                fields.Add((f.label, f.value, true));
            }
        }






        keyInfo = fields.FirstOrDefault(f => f.Item1 == MemoFieldMask.KeyInfoLabelFor(type)).Item2 ?? "";




        var totpVal = TotpTextBox.Text.Trim();
        if (!string.IsNullOrEmpty(totpVal) && !fields.Any(f => f.Item1 == "TOTP")) fields.Add(("TOTP", totpVal, true));




        var entryIconKey = type == "自定义"
            ? (!string.IsNullOrEmpty(_entrySelectedIcon) ? _entrySelectedIcon
                : _editingEntryCard == null ? GetRandomIconKey() : "")
            : "";
        var card = CreateEntryCard(type, name, keyInfo, fields, entryIconKey);
        if (type == "自定义") _entryIconKeys[card] = entryIconKey;

        var entryEntity = new MemoEntry
        {
            Type = type,
            Name = name,
            KeyInfo = keyInfo,
            Fields = fields.Select(f => new EntryField { Label = f.Item1, Value = f.Item2, CanCopy = f.Item3 }).ToList(),
            CreatedAt = DateTime.Now,
            IconKey = entryIconKey,
            WorkspaceId = App.CurrentWorkspaceId
        };

        if (_editingEntryCard != null)
        {

            var old = _editingEntryCard;
            var parent = old.Parent as Panel;
            int idx = parent != null ? parent.Children.IndexOf(old) : -1;
            if (idx < 0)
            {

                for (int i = 0; i < GroupsContainer.Children.Count; i++)
                {
                    if (GroupsContainer.Children[i] == old) { idx = i; parent = GroupsContainer; break; }
                    if (GroupsContainer.Children[i] is Border g && EntryStackOf(g) is { } cp)
                    {
                        int j = cp.Children.IndexOf(old);
                        if (j >= 0) { idx = j; parent = cp; break; }
                    }
                }
            }
            if (parent != null && idx >= 0)
            {
                parent.Children[idx] = card;
            }
            bool wasStarred = _starredEntries.Contains(old);
            bool wasInGroup = _entriesInGroup.Contains(old);



        bool wasInUncategorized = _uncategorizedCard != null
            && ReferenceEquals(parent, EntryStackOf(_uncategorizedCard));
            _entriesInGroup.Remove(old);
            int standaloneIdx = _standaloneEntries.IndexOf(old);
            _standaloneEntries.Remove(old);
            _entryPinIcons.Remove(old);
            _entryStarIcons.Remove(old);
            _entryData.Remove(old);
            _entryExpand.Remove(old);
            _maskedFieldTexts.Remove(old);
            _entryIconKeys.Remove(old);
            _starredEntries.Remove(old);
            _apiProtocols.Remove(old);

            if (_entryIds.TryGetValue(old, out var editId))
            {
                _entryIds[card] = editId;
                _entryCreatedAt[card] = _entryCreatedAt.TryGetValue(old, out var ec) ? ec : DateTime.Now;
                var me = FindEntry(editId);
                if (me != null)
                {
                    me.Type = type; me.Name = name; me.KeyInfo = keyInfo;
                    me.Fields = fields.Select(f => new EntryField { Label = f.Item1, Value = f.Item2, CanCopy = f.Item3 }).ToList();
                    if (type == "自定义") me.IconKey = entryIconKey;
                    if (!string.IsNullOrEmpty(me.Protocol)) _apiProtocols[card] = me.Protocol;
                }
            }
            _entryIds.Remove(old);
            _entryCreatedAt.Remove(old);
            if (_pinnedEntryCards.Remove(old)) { _pinnedEntryCards.Add(card); if (_entryPinIcons.TryGetValue(card, out var ep)) ep.Visibility = Visibility.Visible; }
            if (wasStarred) { _starredEntries.Add(card); if (_entryStarIcons.TryGetValue(card, out var es)) es.Visibility = Visibility.Visible; }
            if (wasInGroup) _entriesInGroup.Add(card);
            else if (!wasInUncategorized) _standaloneEntries.Insert(standaloneIdx < 0 ? 0 : System.Math.Min(standaloneIdx, _standaloneEntries.Count), card);

        }
        else if (_targetGroupCard != null)
        {

            _entriesInGroup.Add(card);

            App.Store?.Database.MemoEntries.Add(entryEntity);
            _entryIds[card] = entryEntity.Id;
            _entryCreatedAt[card] = entryEntity.CreatedAt;
            if (_groupIds.TryGetValue(_targetGroupCard, out var tGid)) entryEntity.GroupId = tGid;
            if (EntryStackOf(_targetGroupCard) is { } entryStack)
            {

                int insIdx = RegionPinnedEntryCard(entryStack) is Border rp
                    ? entryStack.Children.IndexOf(rp) + 1 : 0;
                entryStack.Children.Insert(insIdx, card);
                if (EmptyHintOf(_targetGroupCard) is { } emptyHint)
                    emptyHint.Visibility = Visibility.Collapsed;
                UpdateGroupCount(_targetGroupCard);
            }
            SetGroupCollapsed(_targetGroupCard, false, animate: IsLoaded);
            _targetGroupCard = null!;
        }
        else
        {

            int insIdx = 0;
            if (_pinnedGroupCard != null && GroupsContainer.Children.Contains(_pinnedGroupCard))
                insIdx = GroupsContainer.Children.IndexOf(_pinnedGroupCard) + 1;

            if (RegionPinnedEntryCard(GroupsContainer) is Border topPinned)
            {
                int pe = GroupsContainer.Children.IndexOf(topPinned) + 1;
                if (pe > insIdx) insIdx = pe;
            }
            if (_uncategorizedCard != null && GroupsContainer.Children.Contains(_uncategorizedCard))
            {
                int uc = GroupsContainer.Children.IndexOf(_uncategorizedCard);
                if (insIdx > uc) insIdx = uc;
            }
            GroupsContainer.Children.Insert(insIdx, card);
            _standaloneEntries.Insert(0, card);

            App.Store?.Database.MemoEntries.Add(entryEntity);
            _entryIds[card] = entryEntity.Id;
            _entryCreatedAt[card] = entryEntity.CreatedAt;
        }
        HintText.Visibility = Visibility.Collapsed;
        App.PlayCardEntrance(card);
        if (_editingEntryCard == null)
        {
            SyncUncategorizedCard();


            if (_uncategorizedCard != null && ReferenceEquals(card.Parent, EntryStackOf(_uncategorizedCard)))
                SetGroupCollapsed(_uncategorizedCard, false, animate: IsLoaded);
        }
        else
        {

            var owner = OwningGroupCardByParent(card);
            if (owner != null) SetGroupCollapsed(owner, false, animate: IsLoaded);
            else if (_uncategorizedCard != null && ReferenceEquals(card.Parent, EntryStackOf(_uncategorizedCard)))
                SetGroupCollapsed(_uncategorizedCard, false, animate: IsLoaded);
        }
        PersistAll();
        ApplyCardFilters();
        App.ShowToast(App.GetString(isEdit ? "Common_Toast_Modified" : "Common_Toast_Created"));

        var sb = new Storyboard(); var sx = new DoubleAnimation { To = 0.95, Duration = TimeSpan.FromMilliseconds(100) }; Storyboard.SetTarget(sx, NewEntryConfirmButtonTransform); Storyboard.SetTargetProperty(sx, "ScaleX"); sb.Children.Add(sx);
        var sy = new DoubleAnimation { To = 0.95, Duration = TimeSpan.FromMilliseconds(100) }; Storyboard.SetTarget(sy, NewEntryConfirmButtonTransform); Storyboard.SetTargetProperty(sy, "ScaleY"); sb.Children.Add(sy);
        sb.Begin();
        sb.Completed += (s, ev) => { var sb2 = new Storyboard(); var sx2 = new DoubleAnimation { To = 1.0, Duration = TimeSpan.FromMilliseconds(200) }; Storyboard.SetTarget(sx2, NewEntryConfirmButtonTransform); Storyboard.SetTargetProperty(sx2, "ScaleX"); sb2.Children.Add(sx2); var sy2 = new DoubleAnimation { To = 1.0, Duration = TimeSpan.FromMilliseconds(200) }; Storyboard.SetTarget(sy2, NewEntryConfirmButtonTransform); Storyboard.SetTargetProperty(sy2, "ScaleY"); sb2.Children.Add(sy2); sb2.Completed += (s2, e2) => CloseNewEntryDialog(); sb2.Begin(); };
    }


    public bool FlashEntryById(Guid id)
    {
        foreach (var (card, cid) in _entryIds)
        {
            if (cid != id) continue;

            var owner = OwningGroupCardByParent(card);
            if (owner != null) SetGroupCollapsed(owner, false, animate: false);
            else if (_uncategorizedCard != null && ReferenceEquals(card.Parent, EntryStackOf(_uncategorizedCard)))
                SetGroupCollapsed(_uncategorizedCard, false, animate: false);
            try
            {
                card.UpdateLayout();
                MemoScrollViewer.UpdateLayout();
                var t = card.TransformToVisual(MemoScrollViewer);
                var pt = t.TransformPoint(new Windows.Foundation.Point(0, 0));
                MemoScrollViewer.ChangeView(null, System.Math.Max(0, MemoScrollViewer.VerticalOffset + pt.Y - 20), null, false);
            }
            catch { }
            App.FlashCard(card);
            return true;
        }
        return false;
    }







    public void QuickCaptureMemo(string text)
    {
        var name = text.Trim(); if (name.Length == 0) return;
        var iconKey = GetRandomIconKey();
        var fields = new List<(string, string, bool)>();
        var entryEntity = new MemoEntry
        {
            Type = "自定义",
            Name = name,
            KeyInfo = "",
            Fields = new List<EntryField>(),
            CreatedAt = DateTime.Now,
            IconKey = iconKey,
            WorkspaceId = App.CurrentWorkspaceId
        };
        if (!_storeLoaded)
        {
            App.Store?.Database.MemoEntries.Add(entryEntity);
            _ = App.Store?.SaveAsync();
            App.ShowToast(App.GetString("Common_Toast_Created"));
            return;
        }
        var card = CreateEntryCard("自定义", name, "", fields, iconKey);
        _entryIconKeys[card] = iconKey;

        int insIdx = 0;
        if (_pinnedGroupCard != null && GroupsContainer.Children.Contains(_pinnedGroupCard))
            insIdx = GroupsContainer.Children.IndexOf(_pinnedGroupCard) + 1;

        if (RegionPinnedEntryCard(GroupsContainer) is Border topPinned)
        {
            int pe = GroupsContainer.Children.IndexOf(topPinned) + 1;
            if (pe > insIdx) insIdx = pe;
        }
        if (_uncategorizedCard != null && GroupsContainer.Children.Contains(_uncategorizedCard))
        {
            int uc = GroupsContainer.Children.IndexOf(_uncategorizedCard);
            if (insIdx > uc) insIdx = uc;
        }
        GroupsContainer.Children.Insert(insIdx, card);
        _standaloneEntries.Insert(0, card);
        App.Store?.Database.MemoEntries.Add(entryEntity);
        _entryIds[card] = entryEntity.Id;
        _entryCreatedAt[card] = entryEntity.CreatedAt;
        HintText.Visibility = Visibility.Collapsed;
        App.PlayCardEntrance(card);
        SyncUncategorizedCard();
        if (_uncategorizedCard != null) SetGroupCollapsed(_uncategorizedCard, false, animate: IsLoaded);
        PersistAll();
        ApplyCardFilters();
        App.ShowToast(App.GetString("Common_Toast_Created"));
    }

    public void OpenNewEntryDialog(bool keepEditing = false, bool keepTargetGroup = false)
    {



        if (!keepEditing) _editingEntryCard = null!;
        if (!keepTargetGroup) _targetGroupCard = null!;
        _confirming = false;
        NewEntryDialogHideAnimation.Stop();
        NewEntryDialogShowAnimation.Stop();
        NewEntryDialogTransform.ScaleX = 0.94; NewEntryDialogTransform.ScaleY = 0.94; NewEntryDialogTransform.TranslateY = 24;
        NewEntryDialog.Opacity = 0; NewEntryDialogScrim.Opacity = 0;
        NewEntryDialogTitle.Text = _editingEntryCard != null ? App.GetString("Memo_Entry_EditTitle") : App.GetString("Memo_Entry_NewTitle");
        EntryTypeSection.Visibility = _editingEntryCard != null ? Visibility.Collapsed : Visibility.Visible;

        ResetEntryTypeForms();
        _entryDialogVeilShown = false;
        NewEntryDialogOverlay.Visibility = Visibility.Visible; DialogUi.RegisterDialogClamp(MemoRoot, _dialogMap, NewEntryDialogOverlay, NewEntryDialog, _dialogWidthFit);
        DialogDepth.VeilShow();
        _entryDialogVeilShown = true;
        Motion.StaggerReset(NewEntryDialog);
        Motion.StaggerWire(NewEntryDialogShowAnimation, NewEntryDialog);
        NewEntryDialogShowAnimation.Begin();
    }

    private void CloseNewEntryDialog()
    {
        NewEntryDialogHideAnimation.Completed -= OnNewEntryDialogHideCompleted;
        NewEntryDialogHideAnimation.Completed += OnNewEntryDialogHideCompleted;
        DialogDepth.VeilHide();
        _entryDialogVeilShown = false;
        NewEntryDialogHideAnimation.Begin();
    }

    private void OnNewEntryDialogHideCompleted(object? sender, object e)
    {
        NewEntryDialogHideAnimation.Completed -= OnNewEntryDialogHideCompleted;
        NewEntryDialogOverlay.Visibility = Visibility.Collapsed;
        _entryDialogVeilShown = false;
        _editingEntryCard = null!;
        _targetGroupCard = null!;
    }

    private void CloseNewEntryDialogButton_Click(object sender, RoutedEventArgs e) => CloseNewEntryDialog();
    private void NewEntryDialogScrim_Tapped(object sender, TappedRoutedEventArgs e) { if (ReferenceEquals(e.OriginalSource, NewEntryDialogScrim)) CloseNewEntryDialog(); }

    private void PinGroupCard(Border card)
    {
        if (!ReferenceEquals(_pinnedGroupCard, card) && GroupsContainer.Children.Contains(card))
            _pinnedGroupPriorSlots[card] = GroupsContainer.Children.IndexOf(card);
        if (_pinnedGroupCard != null && _pinnedGroupCard != card && _pinIcons.ContainsKey(_pinnedGroupCard)) _pinIcons[_pinnedGroupCard].Visibility = Visibility.Collapsed;
        if (_pinIcons.ContainsKey(card)) _pinIcons[card].Visibility = Visibility.Visible;
        GroupsContainer.Children.Remove(card); GroupsContainer.Children.Insert(0, card);
        _pinnedGroupCard = card;
        SyncGroupPins();
        PersistAll();
    }

    private void SyncGroupPins()
    {
        var db = App.Store?.Database;
        if (db == null) return;
        Guid? pinnedId = _pinnedGroupCard != null && _groupIds.TryGetValue(_pinnedGroupCard, out var pid) ? pid : null;
        foreach (var g in db.MemoGroups) g.IsPinned = g.Id == pinnedId;
    }

    private void UnpinGroupCard(Border card)
    {
        if (_pinIcons.ContainsKey(card)) _pinIcons[card].Visibility = Visibility.Collapsed;
        if (_pinnedGroupCard == card) _pinnedGroupCard = null!;



        if (GroupsContainer.Children.Contains(card))
        {
            GroupsContainer.Children.Remove(card);
            int insert = _pinnedGroupPriorSlots.TryGetValue(card, out var slot) ? slot : -1;
            _pinnedGroupPriorSlots.Remove(card);
            if (insert < 0 || insert > GroupsContainer.Children.Count) insert = GroupsContainer.Children.Count;
            if (_uncategorizedCard != null && GroupsContainer.Children.Contains(_uncategorizedCard)
                && insert > GroupsContainer.Children.IndexOf(_uncategorizedCard))
                insert = GroupsContainer.Children.IndexOf(_uncategorizedCard);
            GroupsContainer.Children.Insert(insert, card);
        }
        SyncGroupPins();
        PersistAll();
    }

    private void PinEntryCard(Border card)
    {



        var parent = card.Parent as Panel;
        var oldPinned = parent != null ? RegionPinnedEntryCard(parent) : null;
        if (oldPinned != null && !ReferenceEquals(oldPinned, card) && _entryPinIcons.ContainsKey(oldPinned))
            _entryPinIcons[oldPinned].Visibility = Visibility.Collapsed;
        if (_entryPinIcons.ContainsKey(card)) _entryPinIcons[card].Visibility = Visibility.Visible;

        if (parent != null)
        {
            parent.Children.Remove(card);
            parent.Children.Insert(0, card);
        }



        if (_standaloneEntries.Contains(card))
        {
            _standaloneEntries.Remove(card);
            _standaloneEntries.Insert(0, card);
        }

        var db = App.Store?.Database;
        if (db != null)
        {
            if (oldPinned != null && !ReferenceEquals(oldPinned, card) && _entryIds.TryGetValue(oldPinned, out var oldId))
            {
                var oe = db.MemoEntries.FirstOrDefault(x => x.Id == oldId);
                if (oe != null) oe.IsPinned = false;
                _pinnedEntryCards.Remove(oldPinned);
            }
            if (_entryIds.TryGetValue(card, out var newId))
            {
                var ne = db.MemoEntries.FirstOrDefault(x => x.Id == newId);
                if (ne != null) ne.IsPinned = true;
            }
        }
        _pinnedEntryCards.Add(card);
        PersistAll();
    }

    private void UnpinEntryCard(Border card)
    {
        if (_entryPinIcons.ContainsKey(card)) _entryPinIcons[card].Visibility = Visibility.Collapsed;
        _pinnedEntryCards.Remove(card);
        if (_entryIds.TryGetValue(card, out var uid))
        {
            var me = App.Store?.Database.MemoEntries.FirstOrDefault(x => x.Id == uid);
            if (me != null) me.IsPinned = false;
        }
        PersistAll();
    }

    private void StarEntryCard(Border card)
    {
        _starredEntries.Add(card);
        if (_entryStarIcons.ContainsKey(card)) _entryStarIcons[card].Visibility = Visibility.Visible;
        SyncEntryStar(card, true);
    }

    private void UnstarEntryCard(Border card)
    {
        _starredEntries.Remove(card);
        if (_entryStarIcons.ContainsKey(card)) _entryStarIcons[card].Visibility = Visibility.Collapsed;
        SyncEntryStar(card, false);
    }

    private void SyncEntryStar(Border card, bool starred)
    {
        if (_entryIds.TryGetValue(card, out var id)) { var me = FindEntry(id); if (me != null) me.IsStarred = starred; }
        App.Store?.SaveAsync();
    }

    private void StarGroupCard(Border card)
    {
        _starredCards.Add(card);
        if (_starIcons.ContainsKey(card)) _starIcons[card].Visibility = Visibility.Visible;
        SyncGroupStar(card, true);
    }

    private void UnstarGroupCard(Border card)
    {
        _starredCards.Remove(card);
        if (_starIcons.ContainsKey(card)) _starIcons[card].Visibility = Visibility.Collapsed;
        SyncGroupStar(card, false);
    }

    private void SyncGroupStar(Border card, bool starred)
    {
        if (_groupIds.TryGetValue(card, out var id)) { var g = FindGroup(id); if (g != null) g.IsStarred = starred; }
        App.Store?.SaveAsync();
    }

    private void OpenEditGroupDialog()
    {
        if (_currentGroupCard == null || !_groupNameTexts.ContainsKey(_currentGroupCard)) return;
        EditGroupNameTextBox.Text = _groupNameTexts[_currentGroupCard].Text;
        _editGroupOrigName = EditGroupNameTextBox.Text.Trim();
        EditGroupDialogTransform.ScaleX = 0.94; EditGroupDialogTransform.ScaleY = 0.94; EditGroupDialogTransform.TranslateY = 24;
        EditGroupDialog.Opacity = 0; EditGroupScrim.Opacity = 0;
        EditGroupOverlay.Visibility = Visibility.Visible; DialogUi.RegisterDialogClamp(MemoRoot, _dialogMap, EditGroupOverlay, EditGroupDialog, _dialogWidthFit);
        DialogDepth.VeilShow();
        EditGroupShowAnimation.Begin();
        UpdateEditGroupConfirmState();
    }


    private void UpdateEditGroupConfirmState()
    {
        string name = EditGroupNameTextBox.Text.Trim();
        bool valid = !string.IsNullOrWhiteSpace(name) && name != _editGroupOrigName;
        EditGroupConfirmButton.IsEnabled = valid;
    }

    private void EditGroupNameTextBox_TextChanged(object sender, TextChangedEventArgs e) => UpdateEditGroupConfirmState();

    private void CloseEditGroupDialog() { EditGroupHideAnimation.Completed -= OnEditGroupHideCompleted; EditGroupHideAnimation.Completed += OnEditGroupHideCompleted; DialogDepth.VeilHide(); EditGroupHideAnimation.Begin(); }
    private void OnEditGroupHideCompleted(object? sender, object e) { EditGroupHideAnimation.Completed -= OnEditGroupHideCompleted; EditGroupOverlay.Visibility = Visibility.Collapsed; }
    private void EditGroupCloseButton_Click(object sender, RoutedEventArgs e) => CloseEditGroupDialog();
    private void EditGroupScrim_Tapped(object sender, TappedRoutedEventArgs e) { if (ReferenceEquals(e.OriginalSource, EditGroupScrim)) CloseEditGroupDialog(); }

    private void EditGroupConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        string nn = EditGroupNameTextBox.Text.Trim(); if (string.IsNullOrWhiteSpace(nn)) return;
        if (_currentGroupCard != null && _groupNameTexts.ContainsKey(_currentGroupCard))
        {
            _groupNameTexts[_currentGroupCard].Text = nn;

            if (_groupData.TryGetValue(_currentGroupCard, out var gd))
                _groupData[_currentGroupCard] = (nn, gd.iconKey);

            if (_groupIds.TryGetValue(_currentGroupCard, out var egid)) { var eg = FindGroup(egid); if (eg != null) eg.Name = nn; }


            SetGroupCollapsed(_currentGroupCard, false, animate: IsLoaded);
        }
        PersistAll();
        App.ShowToast(App.GetString("Common_Toast_Modified"));
        CloseEditGroupDialog();
    }

    private void OpenDeleteConfirmDialog(bool isGroup)
    {
        _deleteConfirming = false;

        DeleteConfirmMessageText.Text = isGroup
            ? App.GetString("Memo_Group_Delete_ConfirmTip")
            : App.GetString("Memo_Delete_ConfirmTip");

        DeleteConfirmTitleText.Foreground = isGroup
            ? App.GetBrush("AppDangerTextBrush")
            : App.GetBrush("AppPrimaryButtonBrush");

        DeleteConfirmMessageText.Foreground = isGroup
            ? App.GetBrush("AppDangerTextBrush")
            : App.GetBrush("AppTextPrimaryBrush");
        DeleteConfirmButton.Visibility = isGroup ? Visibility.Collapsed : Visibility.Visible;
        DeleteConfirmRedButton.Visibility = isGroup ? Visibility.Visible : Visibility.Collapsed;
        DeleteConfirmDialogTransform.ScaleX = 0.94; DeleteConfirmDialogTransform.ScaleY = 0.94; DeleteConfirmDialogTransform.TranslateY = 24;
        DeleteConfirmDialog.Opacity = 0; DeleteConfirmScrim.Opacity = 0;
        DeleteConfirmHideAnimation.Stop();
        DeleteConfirmOverlay.Visibility = Visibility.Visible; DialogUi.RegisterDialogClamp(MemoRoot, _dialogMap, DeleteConfirmOverlay, DeleteConfirmDialog, _dialogWidthFit);
        DialogDepth.VeilShow();
        DeleteConfirmShowAnimation.Begin();
    }

    private void CloseDeleteConfirmDialog() { DeleteConfirmHideAnimation.Completed -= OnDeleteConfirmHideCompleted; DeleteConfirmHideAnimation.Completed += OnDeleteConfirmHideCompleted; DialogDepth.VeilHide(); DeleteConfirmHideAnimation.Begin(); }
    private void OnDeleteConfirmHideCompleted(object? sender, object e) { DeleteConfirmHideAnimation.Completed -= OnDeleteConfirmHideCompleted; DeleteConfirmOverlay.Visibility = Visibility.Collapsed; _currentEntryCard = null!; _currentGroupCard = null!; _deleteConfirming = false; }
    private void DeleteConfirmCloseButton_Click(object sender, RoutedEventArgs e) => CloseDeleteConfirmDialog();
    private void DeleteCancelButton_Click(object sender, RoutedEventArgs e) => CloseDeleteConfirmDialog();
    private void DeleteConfirmScrim_Tapped(object sender, TappedRoutedEventArgs e) { if (ReferenceEquals(e.OriginalSource, DeleteConfirmScrim)) CloseDeleteConfirmDialog(); }

    private bool _deleteConfirming;

    private void DeleteConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        if (_deleteConfirming) return;
        _deleteConfirming = true;
        var sb = new Storyboard(); var sx = new DoubleAnimation { To = 0.95, Duration = TimeSpan.FromMilliseconds(100) }; Storyboard.SetTarget(sx, DeleteConfirmButtonTransform); Storyboard.SetTargetProperty(sx, "ScaleX"); sb.Children.Add(sx);
        var sy = new DoubleAnimation { To = 0.95, Duration = TimeSpan.FromMilliseconds(100) }; Storyboard.SetTarget(sy, DeleteConfirmButtonTransform); Storyboard.SetTargetProperty(sy, "ScaleY"); sb.Children.Add(sy);
        sb.Completed += (s, ev) =>
        {
            if (_currentEntryCard != null)
            {

                if (_entriesInGroup.Contains(_currentEntryCard))
                {
                    var parent = _currentEntryCard.Parent as Panel;
                    var delEntryCard = _currentEntryCard;
                    var owningGroupCard = OwningGroupCardByParent(delEntryCard);



                    App.PlayCardRemoval(parent!, delEntryCard, _dragging, () =>
                    {


                        if (owningGroupCard != null)
                            UpdateGroupCount(owningGroupCard);

                        _standaloneEntries.Remove(delEntryCard);
                        _entriesInGroup.Remove(delEntryCard);
                        _entryData.Remove(delEntryCard);
                        _entryExpand.Remove(delEntryCard);
                        _maskedFieldTexts.Remove(delEntryCard);
                        _entryIconKeys.Remove(delEntryCard);
                        _entryPinIcons.Remove(delEntryCard);
                        _entryStarIcons.Remove(delEntryCard);
                        _starredEntries.Remove(delEntryCard);
                        _apiProtocols.Remove(delEntryCard);
                        if (_entryIds.Remove(delEntryCard, out var delEid))
                        {
                            var me = App.Store?.Database.MemoEntries.FirstOrDefault(x => x.Id == delEid);
                            if (me != null) { me.IsDeleted = true; me.DeletedAt = DateTime.Now; me.IsPinned = false; me.IsStarred = false; }
                        }
                        _entryCreatedAt.Remove(delEntryCard);
                        _pinnedEntryCards.Remove(delEntryCard);
                        _currentEntryCard = null!;
                        if (GroupsContainer.Children.Count == 0) UpdateHintVisibility();
                        SyncUncategorizedCard();
                        ApplyCardFilters();
                        PersistAll();
                        App.ShowToast(App.GetString("Common_Toast_Deleted"));
                        CloseDeleteConfirmDialog();
                    });
                }
                else
                {
                    var delEntryCard = _currentEntryCard;
                    var parent = delEntryCard.Parent as Panel;

                    App.PlayCardRemoval(parent!, delEntryCard, _dragging, () =>
                    {
                        _standaloneEntries.Remove(delEntryCard);
                        _entriesInGroup.Remove(delEntryCard);
                        _entryData.Remove(delEntryCard);
                        _entryExpand.Remove(delEntryCard);
                        _maskedFieldTexts.Remove(delEntryCard);
                        _entryIconKeys.Remove(delEntryCard);
                        _entryPinIcons.Remove(delEntryCard);
                        _entryStarIcons.Remove(delEntryCard);
                        _starredEntries.Remove(delEntryCard);
                        _apiProtocols.Remove(delEntryCard);
                        if (_entryIds.Remove(delEntryCard, out var delEid))
                        {
                            var me = App.Store?.Database.MemoEntries.FirstOrDefault(x => x.Id == delEid);
                            if (me != null) { me.IsDeleted = true; me.DeletedAt = DateTime.Now; me.IsPinned = false; me.IsStarred = false; }
                        }
                        _entryCreatedAt.Remove(delEntryCard);
                        _pinnedEntryCards.Remove(delEntryCard);
                        _currentEntryCard = null!;
                        if (GroupsContainer.Children.Count == 0) UpdateHintVisibility();
                        SyncUncategorizedCard();
                        ApplyCardFilters();
                        PersistAll();
                        App.ShowToast(App.GetString("Common_Toast_Deleted"));
                        CloseDeleteConfirmDialog();
                    });
                }
            }
            else if (_currentGroupCard != null)
            {

                if (!GroupsContainer.Children.Contains(_currentGroupCard))
                {
                    CloseDeleteConfirmDialog();
                    return;
                }

                if (EntryStackOf(_currentGroupCard) is { } entryStack)
                {
                    var rescued = new List<UIElement>();
                    foreach (var child in entryStack.Children) rescued.Add(child);
                    entryStack.Children.Clear();
                    if (EmptyHintOf(_currentGroupCard) is { } emptyHint)
                        emptyHint.Visibility = Visibility.Visible;
                    int idx = GroupsContainer.Children.IndexOf(_currentGroupCard);



                    int standaloneIdx = 0;
                    foreach (var sibling in GroupsContainer.Children)
                    {
                        if (ReferenceEquals(sibling, _currentGroupCard)) break;
                        if (sibling is Border sb && _entryIds.ContainsKey(sb)) standaloneIdx++;
                    }
                    idx++;
                    foreach (var entry in rescued)
                    {
                        if (entry is Border eb)
                        {
                            eb.Margin = new Thickness(0);
                            _standaloneEntries.Insert(standaloneIdx++, eb);
                            _entriesInGroup.Remove(eb);

                            if (_entryIds.TryGetValue(eb, out var rid)) { var me = FindEntry(rid); if (me != null) me.GroupId = null; }
                            StripEntryPersonalMarks(eb);
                        }
                        GroupsContainer.Children.Insert(idx++, entry);
                    }
                }
                _groupCollapsed.Remove(GroupKeyOf(_currentGroupCard));
                _groupArrows.Remove(_currentGroupCard);
                _groupCountTexts.Remove(_currentGroupCard);
                var delGroupCard = _currentGroupCard;

                App.PlayCardRemoval(GroupsContainer, delGroupCard, _dragging, () =>
                {
                    _groupNameTexts.Remove(delGroupCard);
                    _groupData.Remove(delGroupCard);

                    if (_groupIds.Remove(delGroupCard, out var delGid))
                    {
                        App.Store?.Database.MemoGroups.RemoveAll(x => x.Id == delGid);

                        foreach (var me in App.Store?.Database.MemoEntries ?? new())
                            if (me.IsDeleted && me.GroupId == delGid) { me.GroupId = null; me.IsPinned = false; me.IsStarred = false; }
                    }
                    _groupCreatedAt.Remove(delGroupCard);
                    _pinIcons.Remove(delGroupCard);
                    _starIcons.Remove(delGroupCard);
                    _starredCards.Remove(delGroupCard);
                    _groupCountTexts.Remove(delGroupCard);
                    if (_pinnedGroupCard == delGroupCard) _pinnedGroupCard = null!;
                    _currentGroupCard = null!;
                    if (GroupsContainer.Children.Count == 0) UpdateHintVisibility();
                    SyncUncategorizedCard();
                    if (_uncategorizedCard != null) SetGroupCollapsed(_uncategorizedCard, false, animate: IsLoaded);
                    PersistAll();
                    ApplyCardFilters();
                    App.ShowToast(App.GetString("Common_Toast_Deleted"));
                    CloseDeleteConfirmDialog();
                });
            }
        };
        sb.Begin();
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {

        _dialogMap.Clear();
        _dialogWidthFit.Clear();
        _dialogScrollFit.Clear();
        _totpTimer?.Stop();
        _apiCheckCts?.Cancel();
        _apiCheckCts?.Dispose();
        _apiCheckCts = null;
        _apiDiagCts?.Cancel();
        _apiDiagCts?.Dispose();
        _apiDiagCts = null;
        _relayProbeCts?.Cancel();
        _relayProbeCts?.Dispose();
        _relayProbeCts = null;





        if (_renderInProgress) { _renderCts?.Cancel(); App.MainWindow?.RetireTabPage(typeof(BasicMemoPage)); }
        StopRelayProbePulse();
        StopApiCheckPulse();
        StopApiDiagPulse();
        foreach (var cts in _flashCtsMap.Values) { cts.Cancel(); cts.Dispose(); }
        _flashCtsMap.Clear();

        foreach (var kv in _flashOriginalBgs) { try { kv.Key.Background = kv.Value; } catch { } }
        _flashOriginalBgs.Clear();

        NewGroupDialogOverlay.Visibility = Visibility.Collapsed;
        NewEntryDialogOverlay.Visibility = Visibility.Collapsed;
        GenerateOverlay.Visibility = Visibility.Collapsed;
        _genTargetSlot = null;
        EditGroupOverlay.Visibility = Visibility.Collapsed;
        DeleteConfirmOverlay.Visibility = Visibility.Collapsed;
        ApiCheckOverlay.Visibility = Visibility.Collapsed;
        ApiProtocolOverlay.Visibility = Visibility.Collapsed;
        ApiDiagOverlay.Visibility = Visibility.Collapsed;
        ApiConfirmOverlay.Visibility = Visibility.Collapsed;
        RelayProbeRunningOverlay.Visibility = Visibility.Collapsed;
        RelayProbeResultOverlay.Visibility = Visibility.Collapsed;
        _relayProbeVeilHeld = false;
        ApiProbeHistoryOverlay.Visibility = Visibility.Collapsed;
        ModelManageOverlay.Visibility = Visibility.Collapsed;
        ModelCustomOverlay.Visibility = Visibility.Collapsed;
        _modelManageCard = null;
        _modelManageOfficialModels.Clear();
        _modelManageOfficialStars.Clear();
        _modelCustomStars.Clear();
        _modelManageFetching = false;
        DialogDepth.VeilClear();
        _entryDialogVeilShown = false;
        _targetGroupCard = null!;
        _pinnedGroupPriorSlots.Clear();
        _editingEntryCard = null!;
        _currentEntryCard = null!;
        _currentGroupCard = null!;
        _pendingMoveEntry = null!;
        _apiCheckCard = null;
        _apiDiagCard = null;
        _apiConfirmProceed = null;
        _apiConfirmCard = null;
        _apiConfirmChips.Clear();
        _apiConfirmHiding = false;
        _apiProbeHistoryHiding = false;
        _relayProbeRunningHideGen++;
        _relayProbeResultHideGen++;
        _pendingMenuAction = null!;

        AbortDrag();
        _dragGeneration++;
        _pressArmedCard = null;
        if (_dropIndicator != null && _dragContainer != null) { _dragContainer.Children.Remove(_dropIndicator); _dropIndicator = null; }
        if (_dragGhost != null) { DragLayer.Children.Remove(_dragGhost); _dragGhost = null; }
        _dragCard = null; _dragContainer = null;
        StopAutoScroll();
    }

    private void Page_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Escape) return;
        if (ModelCustomOverlay.Visibility == Visibility.Visible) { CloseModelCustomDialog(); e.Handled = true; return; }
        if (ModelManageOverlay.Visibility == Visibility.Visible) { CloseModelManageDialog(); e.Handled = true; return; }


        if (ApiProbeHistoryOverlay.Visibility == Visibility.Visible) { HideApiProbeHistoryOverlay(); e.Handled = true; return; }
        if (ApiProtocolOverlay.Visibility == Visibility.Visible) { HideApiProtocolDialog(); e.Handled = true; return; }
        if (ApiCheckOverlay.Visibility == Visibility.Visible) { HideApiCheckOverlay(); e.Handled = true; return; }
        if (ApiDiagOverlay.Visibility == Visibility.Visible) { HideApiDiagOverlay(); e.Handled = true; return; }
        if (RelayProbeRunningOverlay.Visibility == Visibility.Visible) { HideRelayProbeRunning(); e.Handled = true; return; }
        if (RelayProbeResultOverlay.Visibility == Visibility.Visible) { HideRelayProbeResult(); e.Handled = true; return; }
        if (ApiConfirmOverlay.Visibility == Visibility.Visible) { HideApiConfirmOverlay(); e.Handled = true; return; }
        if (DeleteConfirmOverlay.Visibility == Visibility.Visible) { CloseDeleteConfirmDialog(); e.Handled = true; return; }
        if (GenerateOverlay.Visibility == Visibility.Visible) { CloseGenerateDialog(); _genTargetSlot = null; e.Handled = true; return; }
        if (NewEntryDialogOverlay.Visibility == Visibility.Visible) { CloseNewEntryDialog(); e.Handled = true; return; }
        if (EditGroupOverlay.Visibility == Visibility.Visible) { CloseEditGroupDialog(); e.Handled = true; return; }
        if (NewGroupDialogOverlay.Visibility == Visibility.Visible) { CloseNewGroupDialog(); e.Handled = true; return; }
    }










    private async void ShowModelManageDialog(Border card)
    {
        if (!_entryData.ContainsKey(card)) return;
        _modelManageCard = card;
        _modelManageOfficialModels.Clear();
        _modelManageFetching = false;

        var stars = ReadModelStars(card);
        _modelManageOfficialStars.Clear();
        foreach (var id in stars.Official) _modelManageOfficialStars.Add(id);
        _modelCustomStars.Clear();
        foreach (var id in stars.Custom) _modelCustomStars.Add(id);

        ModelManageTitle.Text = App.GetString("Memo_ModelManage_OfficialTitle");
        ModelManageOfficialHintText.Text = App.GetString("Memo_ModelManage_OfficialHint");
        ModelManageCloseText.Text = App.GetString("Common_Button_Close");
        ModelManageCustomText.Text = App.GetString("Memo_ModelManage_CustomButton");
        ModelManageStatusText.Text = "";
        ModelManageOfficialPanel.Children.Clear();
        ModelManageOfficialScroll.Visibility = Visibility.Collapsed;
        ModelManageOfficialEmptyText.Visibility = Visibility.Collapsed;

        var (url, key, _) = GetApiEntryFields(card);
        var willFetch = !string.IsNullOrWhiteSpace(url) && !string.IsNullOrWhiteSpace(key);
        ModelManageStatusText.Visibility = willFetch ? Visibility.Visible : Visibility.Collapsed;

        ModelManageDialogTransform.ScaleX = 0.92;
        ModelManageDialogTransform.ScaleY = 0.92;
        ModelManageDialogTransform.TranslateY = 20;
        ModelManageDialog.Opacity = 0;
        ModelManageScrim.Opacity = 0;
        ModelManageOverlay.Visibility = Visibility.Visible;
        DialogUi.RegisterDialogClamp(MemoRoot, _dialogMap, ModelManageOverlay, ModelManageDialog, _dialogWidthFit);
        DialogDepth.VeilShow();
        var show = new Storyboard();
        var scrimIn = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(250) };
        Storyboard.SetTarget(scrimIn, ModelManageScrim);
        Storyboard.SetTargetProperty(scrimIn, "Opacity");
        show.Children.Add(scrimIn);
        var dialogIn = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(300) };
        Storyboard.SetTarget(dialogIn, ModelManageDialog);
        Storyboard.SetTargetProperty(dialogIn, "Opacity");
        show.Children.Add(dialogIn);
        Motion.AddDialogShowTransform(show, ModelManageDialogTransform);
        show.Begin();

        await LoadModelManageOfficialAsync(card);
    }

    private async System.Threading.Tasks.Task LoadModelManageOfficialAsync(Border card)
    {
        if (_modelManageFetching) return;
        _modelManageFetching = true;
        ModelManageOfficialEmptyText.Visibility = Visibility.Collapsed;

        var (url, key, _) = GetApiEntryFields(card);
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(key))
        {
            ShowOfficialEmpty();
            _modelManageFetching = false;
            ModelManageStatusText.Text = "";
            ModelManageStatusText.Visibility = Visibility.Collapsed;
            return;
        }

        ModelManageStatusText.Text = App.GetString("Memo_ModelManage_Syncing");
        try
        {
            var report = await ApiProbeService.ProbeAsync(url, key, recordActivity: false);
            if (!ReferenceEquals(_modelManageCard, card) || ModelManageOverlay.Visibility != Visibility.Visible) return;
            if (report.Status == ApiProbeStatus.Success && report.Models.Length > 0)
            {
                _modelManageOfficialModels.Clear();
                var seenModels = new HashSet<string>(StringComparer.Ordinal);
                foreach (var model in report.Models)
                {
                    var id = (model ?? "").Trim();
                    if (id.Length > 0 && seenModels.Add(id))
                        _modelManageOfficialModels.Add(id);
                }
                BuildOfficialRows();
            }
            else
            {
                ShowOfficialEmpty();
            }
        }
        catch
        {
            ShowOfficialEmpty();
        }
        finally
        {
            _modelManageFetching = false;
            if (ReferenceEquals(_modelManageCard, card))
            {
                ModelManageStatusText.Text = "";
                ModelManageStatusText.Visibility = Visibility.Collapsed;
            }
        }
    }

    private void ShowOfficialEmpty()
    {
        ModelManageOfficialPanel.Children.Clear();
        ModelManageOfficialScroll.Visibility = Visibility.Collapsed;
        ModelManageOfficialEmptyText.Text = App.GetString("Memo_ModelManage_OfficialEmpty");
        ModelManageOfficialEmptyText.Visibility = Visibility.Visible;
    }

    private List<string> SortOfficialModels(IEnumerable<string> models)
        => models
            .OrderByDescending(model => _modelManageOfficialStars.Contains(model))
            .ThenBy(model => model, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private void BuildOfficialRows()
    {
        ModelManageOfficialScroll.Visibility = Visibility.Visible;
        ModelManageOfficialEmptyText.Visibility = Visibility.Collapsed;
        var offset = ModelManageOfficialScroll.VerticalOffset;
        ModelManageOfficialPanel.Children.Clear();

        foreach (var model in SortOfficialModels(_modelManageOfficialModels).Take(200))
            ModelManageOfficialPanel.Children.Add(CreateOfficialRow(model));
        ModelManageOfficialScroll.UpdateLayout();
        ModelManageOfficialScroll.ChangeView(null, offset, null, true);
    }

    private FrameworkElement CreateOfficialRow(string model)
    {
        var row = new Border
        {
            Background = App.GetBrush("AppSurfaceBrush"),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8, 4, 8, 4)
        };
        var grid = new Grid { ColumnSpacing = 6 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var starred = _modelManageOfficialStars.Contains(model);
        var star = new Button
        {
            Width = 28,
            Height = 28,
            Style = (Style)Application.Current.Resources["NovaraIconButtonStyle"],
            VerticalAlignment = VerticalAlignment.Center,
            IsTabStop = false,
            Content = new Viewbox
            {
                Width = 14,
                Height = 14,
                Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
                Child = new PathIcon
                {
                    Data = App.CreateGeometry(starred ? IconData.CardStar : IconData.StarOutline),
                    Foreground = starred ? App.GetBrush("AppPrimaryButtonBrush") : App.GetBrush("IconForegroundBrush")
                }
            }
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(star, App.GetString(starred ? "Menu_Unstar" : "Menu_Star"));
        star.Click += (_, _) => ToggleOfficialStar(model);
        Grid.SetColumn(star, 1);
        grid.Children.Add(star);

        var text = new TextBlock
        {
            Text = model,
            FontSize = 12,
            Foreground = App.GetBrush("AppTextPrimaryBrush"),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetColumn(text, 0);
        grid.Children.Add(text);

        var copy = new Button
        {
            Width = 28,
            Height = 28,
            Style = (Style)Application.Current.Resources["NovaraIconButtonStyle"],
            VerticalAlignment = VerticalAlignment.Center,
            IsTabStop = false,
            Content = new Viewbox
            {
                Width = 12,
                Height = 12,
                Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
                Child = new PathIcon { Data = App.CreateGeometry(IconData.Copy), Foreground = App.GetBrush("IconForegroundBrush") }
            }
        };
        Grid.SetColumn(copy, 2);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(copy, App.GetString("Memo_ModelManage_Copy"));
        copy.Click += (_, _) => CopyModelText(model);
        grid.Children.Add(copy);

        row.Child = grid;
        return row;
    }

    private void ToggleOfficialStar(string model)
    {
        var card = _modelManageCard;
        if (card == null) return;
        if (!_modelManageOfficialStars.Remove(model)) _modelManageOfficialStars.Add(model);
        UpdateEntryFields(card, (ModelStarFieldLabel, FormatModelStars()));
        BuildOfficialRows();
    }


    private void ShowModelCustomDialog()
    {
        var card = _modelManageCard;
        if (card == null) return;

        _modelCustomStarsSnapshot = new HashSet<string>(_modelCustomStars, StringComparer.Ordinal);

        ModelCustomTitle.Text = App.GetString("Memo_ModelManage_CustomTitle");
        ModelCustomHintText.Text = App.GetString("Memo_ModelManage_CustomHint");
        ModelCustomAddText.Text = App.GetString("Memo_ModelManage_Add");
        ModelCustomCancelText.Text = App.GetString("Common_Button_Cancel");
        ModelCustomSaveText.Text = App.GetString("Common_Button_Save");
        ModelCustomAddTextBox.PlaceholderText = App.GetString("Memo_ModelManage_Placeholder");
        ModelCustomAddTextBox.Text = "";
        ModelCustomRowsPanel.Children.Clear();

        var models = GetCustomModels(card);


        _modelCustomValuesSnapshot = new List<string>(models);
        if (models.Count == 0) AddModelCustomRow("");
        else foreach (var model in models) AddModelCustomRow(model);
        UpdateModelCustomSaveState();

        ModelCustomDialogTransform.ScaleX = 0.92;
        ModelCustomDialogTransform.ScaleY = 0.92;
        ModelCustomDialogTransform.TranslateY = 20;
        ModelCustomDialog.Opacity = 0;
        ModelCustomScrim.Opacity = 0;
        ModelCustomOverlay.Visibility = Visibility.Visible;
        DialogUi.RegisterDialogClamp(MemoRoot, _dialogMap, ModelCustomOverlay, ModelCustomDialog, _dialogWidthFit);
        DialogDepth.VeilShow();
        var show = new Storyboard();
        var scrimIn = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(250) };
        Storyboard.SetTarget(scrimIn, ModelCustomScrim);
        Storyboard.SetTargetProperty(scrimIn, "Opacity");
        show.Children.Add(scrimIn);
        var dialogIn = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(300) };
        Storyboard.SetTarget(dialogIn, ModelCustomDialog);
        Storyboard.SetTargetProperty(dialogIn, "Opacity");
        show.Children.Add(dialogIn);
        Motion.AddDialogShowTransform(show, ModelCustomDialogTransform);
        show.Begin();
    }

    private TextBox AddModelCustomRow(string value)
    {
        var row = new Grid { ColumnSpacing = 6 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var box = new TextBox
        {
            Style = (Style)Application.Current.Resources["NovaraTextBoxStyle"],
            Text = value,
            FontSize = 13,
            MinHeight = 36,
            MaxLength = 500,
            AcceptsReturn = false,
            TextWrapping = TextWrapping.NoWrap,
            PlaceholderText = App.GetString("Memo_ModelManage_Placeholder"),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(box, 0);
        box.TextChanged += (_, _) => UpdateModelCustomSaveState();

        var starred = _modelCustomStars.Contains(value.Trim());
        var starIcon = new PathIcon
        {
            Data = App.CreateGeometry(starred ? IconData.CardStar : IconData.StarOutline),
            Foreground = starred ? App.GetBrush("AppPrimaryButtonBrush") : App.GetBrush("IconForegroundBrush")
        };
        var star = new Button
        {
            Width = 28,
            Height = 28,
            Style = (Style)Application.Current.Resources["NovaraFlatIconButtonStyle"],
            VerticalAlignment = VerticalAlignment.Center,
            IsTabStop = false,
            Content = new Viewbox { Width = 14, Height = 14, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform, Child = starIcon }
        };
        Grid.SetColumn(star, 1);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(star, App.GetString(starred ? "Menu_Unstar" : "Menu_Star"));
        star.Click += (_, _) =>
        {
            var text = box.Text.Trim();
            if (text.Length == 0) return;
            var nowStarred = !_modelCustomStars.Contains(text);
            if (nowStarred) _modelCustomStars.Add(text); else _modelCustomStars.Remove(text);
            starIcon.Data = App.CreateGeometry(nowStarred ? IconData.CardStar : IconData.StarOutline);
            starIcon.Foreground = nowStarred ? App.GetBrush("AppPrimaryButtonBrush") : App.GetBrush("IconForegroundBrush");
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(star, App.GetString(nowStarred ? "Menu_Unstar" : "Menu_Star"));
        };

        var copy = new Button
        {
            Width = 28,
            Height = 28,
            Style = (Style)Application.Current.Resources["NovaraFlatIconButtonStyle"],
            VerticalAlignment = VerticalAlignment.Center,
            IsTabStop = false,
            Content = new Viewbox { Width = 12, Height = 12, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform, Child = new PathIcon { Data = App.CreateGeometry(IconData.Copy), Foreground = App.GetBrush("IconForegroundBrush") } }
        };
        Grid.SetColumn(copy, 2);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(copy, App.GetString("Memo_ModelManage_Copy"));
        copy.Click += (_, _) => CopyModelText(box.Text);

        var delete = new Button
        {
            Width = 28,
            Height = 28,
            Style = (Style)Application.Current.Resources["NovaraFlatIconButtonStyle"],
            VerticalAlignment = VerticalAlignment.Center,
            IsTabStop = false,
            Content = new Viewbox { Width = 12, Height = 12, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform, Child = new PathIcon { Data = App.CreateGeometry(IconData.Delete), Foreground = App.GetBrush("IconForegroundBrush") } }
        };
        Grid.SetColumn(delete, 3);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(delete, App.GetString("Common_Button_Delete"));
        delete.Click += (_, _) =>
        {
            ModelCustomRowsPanel.Children.Remove(row);
            if (ModelCustomRowsPanel.Children.Count == 0) AddModelCustomRow("");
            UpdateModelCustomSaveState();
        };

        row.Children.Add(star);
        row.Children.Add(box);
        row.Children.Add(copy);
        row.Children.Add(delete);
        ModelCustomRowsPanel.Children.Add(row);
        UpdateModelCustomSaveState();
        return box;
    }




    private void UpdateModelCustomSaveState()
    {
        var current = CollectModelCustomValues();
        var baseline = _modelCustomValuesSnapshot ?? new List<string>();
        bool valuesDirty = !current.SequenceEqual(baseline, StringComparer.Ordinal);
        bool starsDirty = _modelCustomStarsSnapshot != null
            && !_modelCustomStars.SetEquals(_modelCustomStarsSnapshot);
        ModelCustomSaveButton.IsEnabled = valuesDirty || starsDirty;
    }


    private List<string> CollectModelCustomValues()
    {
        var values = new List<string>();
        foreach (var row in ModelCustomRowsPanel.Children.OfType<Grid>())
        {
            var box = row.Children.OfType<TextBox>().FirstOrDefault();
            var text = box?.Text.Trim() ?? "";
            if (text.Length > 0 && !values.Contains(text, StringComparer.Ordinal)) values.Add(text);
        }
        return values;
    }

    private void ModelCustomAddButton_Click(object sender, RoutedEventArgs e)
    {
        var text = ModelCustomAddTextBox.Text.Trim();
        ModelCustomAddTextBox.Text = "";
        var box = AddModelCustomRow(text);
        box.Focus(FocusState.Programmatic);
    }

    private void ModelCustomScrim_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, ModelCustomScrim)) CloseModelCustomDialog();
    }

    private void ModelCustomCloseButton_Click(object sender, RoutedEventArgs e) => CloseModelCustomDialog();

    private void ModelCustomCancelButton_Click(object sender, RoutedEventArgs e) => CloseModelCustomDialog();

    private void ModelCustomSaveButton_Click(object sender, RoutedEventArgs e)
    {
        var card = _modelManageCard;
        if (card == null)
        {
            CloseModelCustomDialog();
            return;
        }

        var values = CollectModelCustomValues();

        var present = new HashSet<string>(values, StringComparer.Ordinal);
        _modelCustomStars.RemoveWhere(id => !present.Contains(id));
        UpdateEntryFields(card,
            (ModelIdFieldLabel, string.Join(";", values)),
            (ModelStarFieldLabel, FormatModelStars()));
        ModelManageCustomText.Text = App.GetString("Memo_ModelManage_CustomButton");

        CloseModelCustomDialog(commit: true);
        App.ShowToast(App.GetString("Memo_ModelManage_Saved"));
    }

    private void CloseModelCustomDialog(bool commit = false)
    {


        if (!commit && _modelCustomStarsSnapshot != null)
        {
            _modelCustomStars.Clear();
            foreach (var id in _modelCustomStarsSnapshot) _modelCustomStars.Add(id);
        }
        _modelCustomStarsSnapshot = null;
        _modelCustomValuesSnapshot = null;
        ModelCustomOverlay.Visibility = Visibility.Collapsed;
        ModelCustomDialog.Opacity = 0;
        ModelCustomScrim.Opacity = 0;
        ModelCustomRowsPanel.Children.Clear();
        DialogDepth.VeilHide();
    }

    private void ModelManageScrim_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, ModelManageScrim)) CloseModelManageDialog();
    }

    private void ModelManageCloseButton_Click(object sender, RoutedEventArgs e) => CloseModelManageDialog();

    private void ModelManageCustomButton_Click(object sender, RoutedEventArgs e) => ShowModelCustomDialog();


    private void UpdateEntryFields(Border card, params (string Label, string Value)[] updates)
    {
        if (!_entryData.TryGetValue(card, out var data)) return;

        var updated = data.fields.ToList();
        foreach (var (label, value) in updates)
        {
            var index = updated.FindIndex(f => f.Item1 == label);
            if (index >= 0) updated.RemoveAt(index);
            var insertAt = index < 0 ? updated.Count : System.Math.Min(index, updated.Count);
            if (!string.IsNullOrEmpty(value)) updated.Insert(insertAt, (label, value, true));
        }

        _entryData[card] = (data.type, data.name, data.keyInfo, updated);
        if (card.Tag is StackPanel panel && _maskedFieldTexts.TryGetValue(card, out var masked))
            BuildEntryFieldRows(panel, updated, masked);

        if (_entryIds.TryGetValue(card, out var entryId))
        {
            var entry = FindEntry(entryId);
            if (entry != null)
            {
                entry.Fields = updated.Select(f => new EntryField { Label = f.Item1, Value = f.Item2, CanCopy = f.Item3 }).ToList();
                _ = App.Store?.SaveAsync();
            }
        }
    }

    private List<string> GetCustomModels(Border card)
        => ModelIdList.Parse(GetApiEntryFields(card).Model).Items
            .Select(id => id.Trim())
            .Where(id => id.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();

    private (HashSet<string> Official, HashSet<string> Custom) ReadModelStars(Border card)
    {
        var official = new HashSet<string>(StringComparer.Ordinal);
        var custom = new HashSet<string>(StringComparer.Ordinal);
        if (!_entryData.TryGetValue(card, out var data)) return (official, custom);

        var raw = data.fields.FirstOrDefault(f => f.Item1 == ModelStarFieldLabel).Item2 ?? "";
        foreach (var token in raw.Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var item = token.Trim();
            if (item.StartsWith("official:", StringComparison.Ordinal))
            {
                var id = item[9..].Trim();
                if (id.Length > 0) official.Add(id);
            }
            else if (item.StartsWith("custom:", StringComparison.Ordinal))
            {
                var id = item[7..].Trim();
                if (id.Length > 0) custom.Add(id);
            }
        }
        return (official, custom);
    }

    private string FormatModelStars()
        => string.Join(";",
            _modelManageOfficialStars.Select(id => "official:" + id)
                .Concat(_modelCustomStars.Select(id => "custom:" + id)));

    private void CopyModelText(string text) => CopyTextToClipboard(text);

    private void CloseModelManageDialog()
    {
        ModelManageOverlay.Visibility = Visibility.Collapsed;
        ModelManageDialog.Opacity = 0;
        ModelManageScrim.Opacity = 0;
        ModelManageStatusText.Visibility = Visibility.Collapsed;
        ModelManageOfficialPanel.Children.Clear();
        _modelManageCard = null;
        _modelManageFetching = false;
        _modelManageOfficialModels.Clear();
        _modelManageOfficialStars.Clear();
        _modelCustomStars.Clear();
        DialogDepth.VeilHide();
    }









    private void BeginApiProbeUi(string title, string detail)
    {
        ApiCheckReportRows.Children.Clear();
        ApiCheckReportPanel.Visibility = Visibility.Collapsed;
        ApiCheckStatusDetail.Text = "";
        SetApiCheckState("probing", title, detail);
    }

    private void ShowApiCheckDialog(Border card)
    {
        if (!_entryData.TryGetValue(card, out var d)) return;
        string url = ""; string key = "";
        foreach (var f in d.fields)
        {
            if (f.Item1 == "URL") url = f.Item2.Trim();
            else if (f.Item1 == "API Key") key = f.Item2.Trim();
        }
        _apiCheckCard = card;


        BeginApiProbeUi(App.GetString("Memo_Api_Checking"), App.GetString("Memo_Api_CheckingHint"));
        ShowApiCheckOverlay();
        if (string.IsNullOrWhiteSpace(url))
        {
            SetApiCheckState("fail", App.GetString("Memo_Api_MissingUrl_Title"), App.GetString("Memo_Api_MissingUrl_Desc"), true);
            return;
        }
        if (string.IsNullOrWhiteSpace(key))
        {
            SetApiCheckState("fail", App.GetString("Memo_Api_MissingKey_Title"), App.GetString("Memo_Api_MissingKey_Desc"), true);
            return;
        }
        _ = RunAutoProbeAsync(url, key);
    }

    private void SetApiCheckState(string kind, string title, string detail, bool warn = false)
    {
        if (kind == "probing") StartApiCheckPulse(); else StopApiCheckPulse();
        ApiCheckStatusText.Text = title;
        ApiCheckStatusDetail.Text = detail;



        ApiCheckStatusDetail.Visibility = string.IsNullOrEmpty(detail) ? Visibility.Collapsed : Visibility.Visible;
        ApiCheckStatusText.Foreground = kind switch
        {
            "success" => new SolidColorBrush(Color.FromArgb(0xFF, 0x4C, 0xAF, 0x50)),
            "fail" => new SolidColorBrush(warn ? Color.FromArgb(0xFF, 0xFF, 0xB3, 0x00) : ((SolidColorBrush)App.GetBrush("AppDangerTextBrush")).Color),
            _ => App.GetBrush("AppTextPrimaryBrush")
        };
        ApiCheckAdvancedButton.Visibility = kind == "fail" ? Visibility.Visible : Visibility.Collapsed;
    }






    private static string TruncateProbeDetail(string detail)
    {
        detail = (detail ?? string.Empty).Replace('\n', ' ').Replace('\r', ' ');
        return detail.Length <= 120 ? detail : detail[..120];
    }



    private static string TruncateDetail(string? s)
    {
        s ??= "";
        return s.Length <= 1024 ? s : s[..1024] + "…";
    }

    private bool _apiProbeHistoryHiding;

    private void ShowApiProbeHistoryOverlay()
    {
        _apiProbeHistoryHiding = false;
        BuildApiProbeHistoryRows();
        ApiProbeHistoryDialogTransform.ScaleX = 0.94; ApiProbeHistoryDialogTransform.ScaleY = 0.94; ApiProbeHistoryDialogTransform.TranslateY = 24;
        ApiProbeHistoryDialog.Opacity = 0; ApiProbeHistoryScrim.Opacity = 0;
        ApiProbeHistoryOverlay.Visibility = Visibility.Visible; DialogUi.RegisterDialogClamp(MemoRoot, _dialogMap, ApiProbeHistoryOverlay, ApiProbeHistoryDialog, _dialogWidthFit);

        _dialogScrollFit.Fit(ApiProbeHistoryScroll, 180, MemoRoot.ActualHeight);


        DialogDepth.VeilShow();
        var sb = new Storyboard();
        var si = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(250) };
        Storyboard.SetTarget(si, ApiProbeHistoryScrim); Storyboard.SetTargetProperty(si, "Opacity"); sb.Children.Add(si);
        var di = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(300) };
        Storyboard.SetTarget(di, ApiProbeHistoryDialog); Storyboard.SetTargetProperty(di, "Opacity"); sb.Children.Add(di);
        Motion.AddDialogShowTransform(sb, ApiProbeHistoryDialogTransform);
        sb.Begin();
    }

    private void HideApiProbeHistoryOverlay()
    {
        if (_apiProbeHistoryHiding) return;
        _apiProbeHistoryHiding = true;
        DialogDepth.VeilHide();
        var sb = new Storyboard();
        var so = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(so, ApiProbeHistoryScrim); Storyboard.SetTargetProperty(so, "Opacity"); sb.Children.Add(so);
        var d = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(d, ApiProbeHistoryDialog); Storyboard.SetTargetProperty(d, "Opacity"); sb.Children.Add(d);
        Motion.AddDialogHideTransform(sb, ApiProbeHistoryDialogTransform);
        sb.Completed += (s, ev) =>
        {
            sb.Stop();
            ApiProbeHistoryOverlay.Visibility = Visibility.Collapsed;
            _apiProbeHistoryHiding = false;
        };
        sb.Begin();
    }

    private void ApiProbeHistoryCloseButton_Click(object sender, RoutedEventArgs e) => HideApiProbeHistoryOverlay();

    private void ApiProbeHistoryScrim_Tapped(object sender, TappedRoutedEventArgs e)
    { if (ReferenceEquals(e.OriginalSource, ApiProbeHistoryScrim)) HideApiProbeHistoryOverlay(); }

    private void ApiProbeHistoryClearButton_Click(object sender, RoutedEventArgs e)
    {
        var cleared = Novara.Services.ApiProbeHistoryLog.Clear();
        BuildApiProbeHistoryRows();


        App.ShowToast(App.GetString(cleared ? "Common_Toast_Cleared" : "Common_Toast_Failed"),
            cleared ? ToastTone.Success : ToastTone.Error);
    }

    private void BuildApiProbeHistoryRows()
    {
        ApiProbeHistoryRows.Children.Clear();

        Novara.Services.ApiProbeHistoryLog.WaitForPendingWrites();


        var entries = Novara.Services.ApiProbeHistoryLog.ReadRecent(80);
        if (entries.Count == 0)
        {
            ApiProbeHistoryRows.Children.Add(new TextBlock { Text = App.GetString("Memo_Api_History_Empty"), FontSize = 12, Foreground = App.GetBrush("AppTextTertiaryBrush") });
            return;
        }
        foreach (var e in entries)
        {
            var kindLabel = e.Kind switch
            {
                "diagnose" => App.GetString("Memo_Api_Kind_Diag"),
                "relay" => App.GetString("Memo_Api_Kind_Relay"),
                _ => App.GetString("Memo_Api_Kind_Probe"),
            };
            var grid = new Grid { ColumnSpacing = 8 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var kind = new TextBlock { Text = kindLabel, FontSize = 11, Foreground = App.GetBrush("AppTextTertiaryBrush"), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(kind, 0);
            grid.Children.Add(kind);
            var host = new TextBlock { Text = string.IsNullOrEmpty(e.Host) ? "—" : e.Host, FontSize = 12, Foreground = App.GetBrush("AppTextPrimaryBrush"), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(host, 1);
            grid.Children.Add(host);
            var right = new TextBlock
            {
                FontSize = 11,
                Foreground = App.GetBrush("AppTextSecondaryBrush"),
                VerticalAlignment = VerticalAlignment.Center,


                Text = ProbeHistoryStatusText(e.Kind, e.Status) + " · " + (e.LatencyMs < 0 ? "—" : e.LatencyMs + " ms") + " · " + e.Utc.ToLocalTime().ToString("MM-dd HH:mm")
                       + (!string.IsNullOrEmpty(e.Detail) && e.Detail.Contains("incomplete", StringComparison.Ordinal) ? " · " + App.GetString("Memo_Api_History_Incomplete") : ""),
            };
            Grid.SetColumn(right, 2);
            grid.Children.Add(right);
            var row = new Border { Background = App.GetBrush("AppSurfaceOverlayBrush"), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 7, 10, 7) };
            row.Child = grid;
            ApiProbeHistoryRows.Children.Add(row);
        }
    }


    private string ProbeHistoryStatusText(string kind, string? status)
    {
        if (kind == "relay")
        {
            return status switch
            {
                "trusted" => App.GetString("Memo_RelayProbe_Verdict_Trusted"),
                "mostly-trusted" => App.GetString("Memo_RelayProbe_Verdict_MostlyTrusted"),
                "suspicious" => App.GetString("Memo_RelayProbe_Verdict_Suspicious"),
                "high-risk" => App.GetString("Memo_RelayProbe_Verdict_HighRisk"),
                "offline" => App.GetString("Memo_RelayProbe_Verdict_Offline"),
                "unsupported" => App.GetString("Memo_RelayProbe_Verdict_Unsupported"),
                "exception" => App.GetString("Memo_Api_ProbeFail_Title"),
                _ => App.GetString("Memo_RelayProbe_Verdict_Unknown"),
            };
        }
        var s = status ?? "";
        if (s.StartsWith("reachable/", StringComparison.Ordinal)) s = s["reachable/".Length..];
        else if (s.StartsWith("unreachable/", StringComparison.Ordinal)) s = s["unreachable/".Length..];
        return s switch
        {
            "Success" => App.GetString("Memo_Api_Ok_Title"),
            "InvalidKey" => App.GetString("Memo_Api_AuthFail_Title"),
            "InsufficientQuota" => App.GetString("Memo_Api_Quota_Title"),
            "RateLimited" => App.GetString("Memo_Api_RateLimit_Title"),
            "NoModels" => App.GetString("Memo_Api_NoAuto_Title"),
            "Permission" => App.GetString("Memo_Api_Permission_Title"),
            "ServerError" => App.GetString("Memo_Api_ServerError_Title"),
            "NetworkError" => App.GetString("Memo_Api_NetFail_Title"),
            "timeout" => App.GetString("Memo_ApiDiag_Timeout"),
            "exception" => App.GetString("Memo_Api_ProbeFail_Title"),
            _ => s,
        };
    }

    private void ShowApiCheckOverlay()
    {
        ApiCheckDialogTransform.ScaleX = 0.94; ApiCheckDialogTransform.ScaleY = 0.94; ApiCheckDialogTransform.TranslateY = 24;
        ApiCheckDialog.Opacity = 0; ApiCheckScrim.Opacity = 0;
        ApiCheckOverlay.Visibility = Visibility.Visible; DialogUi.RegisterDialogClamp(MemoRoot, _dialogMap, ApiCheckOverlay, ApiCheckDialog, _dialogWidthFit);
        DialogDepth.VeilShow();
        var sb = new Storyboard();
        var si = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(250) };
        Storyboard.SetTarget(si, ApiCheckScrim); Storyboard.SetTargetProperty(si, "Opacity"); sb.Children.Add(si);
        var di = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(300) };
        Storyboard.SetTarget(di, ApiCheckDialog); Storyboard.SetTargetProperty(di, "Opacity"); sb.Children.Add(di);
        Motion.AddDialogShowTransform(sb, ApiCheckDialogTransform);
        sb.Begin();
    }

    private void HideApiCheckOverlay()
    {
        StopApiCheckPulse();
        _apiCheckCts?.Cancel();
        _apiCheckCts?.Dispose();
        _apiCheckCts = null;
        var sb = new Storyboard();
        var so = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(so, ApiCheckScrim); Storyboard.SetTargetProperty(so, "Opacity"); sb.Children.Add(so);
        var d = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(d, ApiCheckDialog); Storyboard.SetTargetProperty(d, "Opacity"); sb.Children.Add(d);
        Motion.AddDialogHideTransform(sb, ApiCheckDialogTransform);
        sb.Completed -= OnApiCheckHideCompleted;
        sb.Completed += OnApiCheckHideCompleted;
        DialogDepth.VeilHide();
        sb.Begin();
    }

    private void OnApiCheckHideCompleted(object? sender, object e)
    {
        ApiCheckOverlay.Visibility = Visibility.Collapsed;
        _apiCheckCard = null;
    }

    private void ApiCheckDialogCloseButton_Click(object sender, RoutedEventArgs e) => HideApiCheckOverlay();
    private void ApiCheckScrim_Tapped(object sender, TappedRoutedEventArgs e) { if (ReferenceEquals(e.OriginalSource, ApiCheckScrim)) HideApiCheckOverlay(); }
    private void ApiCheckAdvancedButton_Click(object sender, RoutedEventArgs e) => ShowApiProtocolDialog();

    private async Task RunAutoProbeAsync(string url, string key)
    {
        System.Threading.CancellationTokenSource? myCts = null;
        try
        {
            _apiCheckCts?.Cancel();
            _apiCheckCts?.Dispose();
            _apiCheckCts = myCts = new System.Threading.CancellationTokenSource();
            var ct = myCts.Token;

            App.ShowToast(App.GetString("NetActivity_Active") + " " + Novara.Services.NetworkActivityService.ExtractHost(url));
            var report = await Novara.Services.ApiProbeService.ProbeAsync(url, key, ct);
            if (myCts.IsCancellationRequested) return;
            if (report.Status == Novara.Services.ApiProbeStatus.Success)
            {


                if (report.Protocol == "bearer") SaveApiProtocol("Bearer");
                else if (report.Protocol == "raw") SaveApiProtocol("NoBearer");
            }
            ApplyProbeReport(report);
        }
        catch (System.OperationCanceledException) when (myCts?.IsCancellationRequested == true)
        {
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"API 自动探测异常: {ex}");
            try { Novara.Services.ApiProbeHistoryLog.RecordProbe(Novara.Services.NetworkActivityService.ExtractHost(url), Novara.Services.ApiProbeStatus.NetworkError, -1, TruncateProbeDetail(ex.Message)); } catch { }
            try { SetApiCheckState("fail", App.GetString("Memo_Api_ProbeFail_Title"), App.GetString("Memo_Api_ProbeException_Desc"), true); }
            catch { }
        }
    }

    private void ApplyProbeReport(Novara.Services.ApiProbeReport report)
    {

        try { Novara.Services.ApiProbeHistoryLog.RecordProbe(Novara.Services.NetworkActivityService.ExtractHost(report.Endpoint), report.Status, report.LatencyMs, TruncateProbeDetail(report.Detail)); } catch { }

        ApiCheckReportRows.Children.Clear();
        void AddRow(string label, string value)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = App.GetBrush("AppTextTertiaryBrush"), VerticalAlignment = VerticalAlignment.Top });
            var val = new TextBlock { Text = value, FontSize = 12, Foreground = App.GetBrush("AppTextPrimaryBrush"), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Top };
            Grid.SetColumn(val, 1);
            grid.Children.Add(val);
            ApiCheckReportRows.Children.Add(grid);
        }

        AddRow(App.GetString("Memo_Api_DetailVendor"), report.Vendor);
        AddRow(App.GetString("Memo_Api_DetailProtocol"), report.Protocol);
        AddRow(App.GetString("Memo_Api_DetailEndpoint"), report.Endpoint);
        AddRow(App.GetString("Memo_Api_DetailLatency"), report.LatencyMs + " ms");
        if (report.Models.Length > 0)
            AddRow(App.GetString("Memo_Api_DetailModels"), report.Models.Length + "（" + string.Join("、", report.Models.Take(5)) + "）");
        ApiCheckReportPanel.Visibility = Visibility.Visible;

        if (report.Status == Novara.Services.ApiProbeStatus.Success)
        {
            SetApiCheckState("success", App.GetString("Memo_Api_Ok_Title"), "");
            return;
        }


        var detail = new System.Text.StringBuilder();
        if (!string.IsNullOrEmpty(report.Detail)) detail.Append(TruncateDetail(report.Detail)).Append('\n');

        if (!string.IsNullOrEmpty(report.KeyHintVendor) &&
            !string.Equals(report.KeyHintVendor, report.Vendor, StringComparison.OrdinalIgnoreCase))
        {
            detail.Append(string.Format(App.GetString("Memo_Api_KeyMismatch"), report.KeyHintVendor, report.Vendor)).Append('\n');
        }
        string hintKey = report.Status switch
        {
            Novara.Services.ApiProbeStatus.InvalidKey => "Memo_Api_HintKey",
            Novara.Services.ApiProbeStatus.InsufficientQuota => "Memo_Api_HintQuota",
            Novara.Services.ApiProbeStatus.RateLimited => "Memo_Api_HintRate",
            Novara.Services.ApiProbeStatus.NoModels => "Memo_Api_Hint404",
            Novara.Services.ApiProbeStatus.Permission => "Memo_Api_HintPermission",
            Novara.Services.ApiProbeStatus.ServerError => "Memo_Api_HintServer",
            Novara.Services.ApiProbeStatus.NetworkError => "Memo_Api_HintNetwork",
            _ => "Memo_Api_HintGeneric",
        };
        detail.Append(App.GetString(hintKey));

        detail.Append('\n').Append(App.GetString("Memo_Api_Hint_TryDeep"));

        var (title, warn) = report.Status switch
        {
            Novara.Services.ApiProbeStatus.InvalidKey => ("Memo_Api_AuthFail_Title", false),
            Novara.Services.ApiProbeStatus.InsufficientQuota => ("Memo_Api_Quota_Title", true),
            Novara.Services.ApiProbeStatus.RateLimited => ("Memo_Api_RateLimit_Title", true),
            Novara.Services.ApiProbeStatus.NoModels => ("Memo_Api_NoAuto_Title", true),
            Novara.Services.ApiProbeStatus.Permission => ("Memo_Api_Permission_Title", false),
            Novara.Services.ApiProbeStatus.ServerError => ("Memo_Api_ServerError_Title", false),
            Novara.Services.ApiProbeStatus.NetworkError => ("Memo_Api_NetFail_Title", false),
            _ => ("Memo_Api_ProbeFail_Title", true),
        };
        SetApiCheckState("fail", App.GetString(title), detail.ToString(), warn);
    }

    private void SaveApiProtocol(string mode)
    {
        if (_apiCheckCard != null)
        {
            _apiProtocols[_apiCheckCard] = mode;

            if (_entryIds.TryGetValue(_apiCheckCard, out var pid))
            {
                var me = FindEntry(pid);
                if (me != null) { me.Protocol = mode; App.Store?.SaveAsync(); }
            }
        }
    }





    private (string Url, string Key, string Model) GetApiEntryFields(Border card)
    {
        string url = "", key = "", model = "";
        if (_entryData.TryGetValue(card, out var d))
            foreach (var f in d.fields)
            {
                if (f.Item1 == "URL") url = f.Item2.Trim();
                else if (f.Item1 == "API Key") key = f.Item2.Trim();
                else if (f.Item1 == "模型 ID") model = f.Item2.Trim();
            }
        return (url, key, model);
    }


    private List<string> GetApiEntryModels(Border card)
    {
        var (_, _, model) = GetApiEntryFields(card);
        return ModelIdList.Distinct(ModelIdList.Parse(model).Items).ToList();
    }

    private async void ShowApiDiagConfirm(Border card)
    {
        var (url, key, _) = GetApiEntryFields(card);
        _apiDiagCard = card;

        ApiDiagReportRows.Children.Clear();
        ApiDiagReportPanel.Visibility = Visibility.Collapsed;
        ApiDiagStatusDetail.Text = "";
        if (string.IsNullOrWhiteSpace(url))
        {
            ShowApiDiagOverlay();
            SetApiDiagState("fail", App.GetString("Memo_Api_MissingUrl_Title"), App.GetString("Memo_Api_MissingUrl_Desc"), true);
            return;
        }
        if (string.IsNullOrWhiteSpace(key))
        {
            ShowApiDiagOverlay();
            SetApiDiagState("fail", App.GetString("Memo_Api_MissingKey_Title"), App.GetString("Memo_Api_MissingKey_Desc"), true);
            return;
        }
        await ShowApiConfirmWithModelsAsync(card, model => StartApiDiag(url, key, model));
    }

    private void StartApiDiag(string url, string key, string model)
    {
        ApiDiagReportRows.Children.Clear();
        ApiDiagReportPanel.Visibility = Visibility.Collapsed;
        ApiDiagStatusDetail.Text = "";
        SetApiDiagState("probing", App.GetString("Memo_ApiDiag_Checking"), App.GetString("Memo_ApiDiag_CheckingHint"));
        ShowApiDiagOverlay();
        _ = RunApiDiagAsync(url, key, model);
    }

    private async Task RunApiDiagAsync(string url, string key, string model)
    {




        var budgetCts = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(180));
        _apiDiagCts?.Cancel();
        _apiDiagCts?.Dispose();
        var cancelCts = new System.Threading.CancellationTokenSource();
        _apiDiagCts = cancelCts;

        using var linkedCts = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(budgetCts.Token, cancelCts.Token);
        try
        {
            var ct = linkedCts.Token;

            App.ShowToast(App.GetString("NetActivity_Active") + " " + Novara.Services.NetworkActivityService.ExtractHost(url));
            var report = await Novara.Services.ApiDiagnoseService.DiagnoseAsync(url, key,model, ct);
            if (budgetCts.IsCancellationRequested)
            {

                try { Novara.Services.ApiProbeHistoryLog.RecordDiagnoseFailure(Novara.Services.NetworkActivityService.ExtractHost(url), "timeout"); } catch { }
                SetApiDiagState("fail", App.GetString("Memo_Api_ProbeFail_Title"), App.GetString("Memo_ApiDiag_Timeout"), true);
            }
            else if (cancelCts.IsCancellationRequested)
            {

                return;
            }
            else ApplyDiagReport(report);
        }
        catch (System.OperationCanceledException) when (budgetCts.IsCancellationRequested)
        {

            try { Novara.Services.ApiProbeHistoryLog.RecordDiagnoseFailure(Novara.Services.NetworkActivityService.ExtractHost(url), "timeout"); } catch { }
            SetApiDiagState("fail", App.GetString("Memo_Api_ProbeFail_Title"), App.GetString("Memo_ApiDiag_Timeout"), true);
        }
        catch (System.OperationCanceledException)
        {


        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"API 诊断异常: {ex}");
            try { Novara.Services.ApiProbeHistoryLog.RecordDiagnoseFailure(Novara.Services.NetworkActivityService.ExtractHost(url), "exception"); } catch { }
            try { SetApiDiagState("fail", App.GetString("Memo_Api_ProbeFail_Title"), App.GetString("Memo_Api_ProbeException_Desc"), true); }
            catch { }
        }
        finally
        {


            budgetCts.Dispose();
        }
    }

    private void ApplyDiagReport(Novara.Services.ApiDiagnoseReport report)
    {

        try { Novara.Services.ApiProbeHistoryLog.RecordDiagnose(Novara.Services.NetworkActivityService.ExtractHost(report.Endpoint), report.Reachable, report.ReachabilityStatus, report.LatencyMs, TruncateProbeDetail(report.BalanceInfer ?? string.Empty)); } catch { }
        ApiDiagReportRows.Children.Clear();
        void AddRow(string label, string value, string status)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var color = status switch
            {
                "pass" => Color.FromArgb(0xFF, 0x4C, 0xAF, 0x50),
                "warn" => Color.FromArgb(0xFF, 0xFF, 0xB3, 0x00),
                "fail" => ((SolidColorBrush)App.GetBrush("AppDangerTextBrush")).Color,
                _ => Color.FromArgb(0xFF, 0x90, 0x90, 0x90),
            };
            var glyph = status switch
            {
                "pass" => "\uE73E",
                "warn" => "\uE7BA",
                "fail" => "\uE783",
                _ => "\uE72A",
            };
            grid.Children.Add(new FontIcon { Glyph = glyph, FontSize = 14, Foreground = new SolidColorBrush(color) });
            var lab = new TextBlock { Text = label, FontSize = 12, Foreground = App.GetBrush("AppTextTertiaryBrush"), VerticalAlignment = VerticalAlignment.Top };
            Grid.SetColumn(lab, 1);
            grid.Children.Add(lab);
            var val = new TextBlock { Text = value, FontSize = 12, Foreground = App.GetBrush("AppTextPrimaryBrush"), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Top };
            Grid.SetColumn(val, 2);
            grid.Children.Add(val);
            ApiDiagReportRows.Children.Add(grid);
        }


        if (!string.IsNullOrEmpty(report.Model))
            AddRow(App.GetString("Memo_Api_DetailModels"), report.Model, "skip");

        string ItemLabel(string key) => key switch
        {
            "reachability" => App.GetString("Memo_ApiDiag_Item_Reachability"),
            "balance" => App.GetString("Memo_ApiDiag_Item_Balance"),
            "metadata" => App.GetString("Memo_ApiDiag_Item_Metadata"),
            _ => App.GetString("Memo_ApiDiag_Item_Latency"),
        };
        string StatusOf(Novara.Services.ApiDiagItemStatus s) => s switch
        {
            Novara.Services.ApiDiagItemStatus.Pass => "pass",
            Novara.Services.ApiDiagItemStatus.Warn => "warn",
            Novara.Services.ApiDiagItemStatus.Fail => "fail",
            _ => "skip",
        };

        foreach (var item in report.Items)
        {
            string value = item.Key switch
            {
                "reachability" when item.Status == Novara.Services.ApiDiagItemStatus.Pass
                    => App.GetString("Memo_ApiDiag_Reachable") + "（" + report.Vendor + "，" + report.Protocol + "）",

                "reachability" when item.Status == Novara.Services.ApiDiagItemStatus.Warn
                    => App.GetString("Memo_ApiDiag_Reachable") + (string.IsNullOrEmpty(item.Evidence) ? "" : "：" + TruncateDetail(item.Evidence)),
                "reachability" => App.GetString("Memo_ApiDiag_Unreachable") + (string.IsNullOrEmpty(item.Evidence) ? "" : "：" + TruncateDetail(item.Evidence)),
                "balance" when item.Status == Novara.Services.ApiDiagItemStatus.Pass
                    => App.GetString("Memo_ApiDiag_BalanceOk"),
                "balance" when item.Summary == "quota"
                    => string.Format(App.GetString("Memo_ApiDiag_BalanceQuota"), TruncateDetail(report.BalanceError)),
                "balance" when item.Summary == "unknown"
                    => string.Format(App.GetString("Memo_ApiDiag_BalanceUnknown"), TruncateDetail(report.BalanceError)),
                "balance" => App.GetString("Memo_ApiDiag_Skipped"),
                "metadata" when item.Status == Novara.Services.ApiDiagItemStatus.Pass
                    => string.IsNullOrEmpty(report.ModelReturned) ? (report.MetadataHeaders.Count + " headers") : TruncateDetail(report.ModelReturned),
                "metadata" => App.GetString("Memo_ApiDiag_MetadataMissing"),
                "latency" when item.Status == Novara.Services.ApiDiagItemStatus.Pass
                    => report.LatencyMs + " ms" + (report.TtftMs.HasValue ? " / TTFT " + report.TtftMs + " ms" : "") + (report.TokensPerSecond.HasValue ? " / " + report.TokensPerSecond.Value.ToString("0.0") + " tok/s" : ""),
                "latency" when item.Summary == "no-ttft"
                    => App.GetString("Memo_ApiDiag_NoTtft") + "（" + report.LatencyMs + " ms）",
                _ => App.GetString("Memo_ApiDiag_Skipped"),
            };
            AddRow(ItemLabel(item.Key), value, StatusOf(item.Status));
        }

        if (!string.IsNullOrEmpty(report.RawErrorBody))
            AddRow("Raw", "Raw：" + TruncateDetail(report.RawErrorBody), "skip");
        ApiDiagReportPanel.Visibility = Visibility.Visible;

        if (report.Reachable) SetApiDiagState("success", App.GetString("Memo_ApiDiag_Reachable") + "｜" + report.TokensConsumed + " tokens", "");


        else SetApiDiagState("fail", App.GetString("Memo_ApiDiag_Unreachable"), TruncateDetail(report.ReachabilityDetail), true);
    }

    private void SetApiDiagState(string kind, string title, string detail, bool warn = false)
    {
        if (kind == "probing") StartApiDiagPulse(); else StopApiDiagPulse();
        ApiDiagStatusText.Text = title;
        ApiDiagStatusDetail.Text = detail;
        ApiDiagStatusDetail.Visibility = string.IsNullOrEmpty(detail) ? Visibility.Collapsed : Visibility.Visible;
        ApiDiagStatusText.Foreground = kind switch
        {
            "success" => new SolidColorBrush(Color.FromArgb(0xFF, 0x4C, 0xAF, 0x50)),
            "fail" => new SolidColorBrush(warn ? Color.FromArgb(0xFF, 0xFF, 0xB3, 0x00) : ((SolidColorBrush)App.GetBrush("AppDangerTextBrush")).Color),
            _ => App.GetBrush("AppTextPrimaryBrush")
        };
    }

    private void ShowApiDiagOverlay()
    {
        ApiDiagDialogTransform.ScaleX = 0.94; ApiDiagDialogTransform.ScaleY = 0.94; ApiDiagDialogTransform.TranslateY = 24;
        ApiDiagDialog.Opacity = 0; ApiDiagScrim.Opacity = 0;
        ApiDiagOverlay.Visibility = Visibility.Visible; DialogUi.RegisterDialogClamp(MemoRoot, _dialogMap, ApiDiagOverlay, ApiDiagDialog, _dialogWidthFit);
        DialogDepth.VeilShow();
        var sb = new Storyboard();
        var si = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(250) };
        Storyboard.SetTarget(si, ApiDiagScrim); Storyboard.SetTargetProperty(si, "Opacity"); sb.Children.Add(si);
        var di = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(300) };
        Storyboard.SetTarget(di, ApiDiagDialog); Storyboard.SetTargetProperty(di, "Opacity"); sb.Children.Add(di);
        Motion.AddDialogShowTransform(sb, ApiDiagDialogTransform);
        sb.Begin();
    }

    private void HideApiDiagOverlay()
    {
        StopApiDiagPulse();
        _apiDiagCts?.Cancel();
        _apiDiagCts?.Dispose();
        _apiDiagCts = null;
        var sb = new Storyboard();
        var so = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(so, ApiDiagScrim); Storyboard.SetTargetProperty(so, "Opacity"); sb.Children.Add(so);
        var d = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(d, ApiDiagDialog); Storyboard.SetTargetProperty(d, "Opacity"); sb.Children.Add(d);
        Motion.AddDialogHideTransform(sb, ApiDiagDialogTransform);
        sb.Completed -= OnApiDiagHideCompleted;
        sb.Completed += OnApiDiagHideCompleted;
        DialogDepth.VeilHide();
        sb.Begin();
    }

    private void OnApiDiagHideCompleted(object? sender, object e)
    {
        ApiDiagOverlay.Visibility = Visibility.Collapsed;
        _apiDiagCard = null;
    }

    private void ApiDiagDialogCloseButton_Click(object sender, RoutedEventArgs e) => HideApiDiagOverlay();
    private void ApiDiagScrim_Tapped(object sender, TappedRoutedEventArgs e) { if (ReferenceEquals(e.OriginalSource, ApiDiagScrim)) HideApiDiagOverlay(); }



    private async Task ShowApiConfirmWithModelsAsync(Border card, System.Action<string> proceed, string? desc = null)
    {
        var gen = ++_apiConfirmModelGen;
        _apiConfirmCard = card;
        ResetApiConfirmModelSection();
        ShowApiConfirmOverlay(() =>
        {
            var selected = GetSelectedApiConfirmModel();

            proceed(selected);
        }, desc);
        await LoadApiConfirmModelsAsync(card, gen);
    }

    private void ResetApiConfirmModelSection()
    {
        _apiConfirmChips.Clear();
        ApiConfirmModelChipsPanel.Children.Clear();
        ApiConfirmModelTitle.Text = App.GetString("Memo_ApiConfirm_ModelTitle");
        ApiConfirmModelStatus.Text = App.GetString("Memo_ApiConfirm_Fetching");
        ApiConfirmModelStatus.Visibility = Visibility.Visible;
        ApiConfirmModelScroll.Visibility = Visibility.Visible;
        ApiConfirmModelEmptyText.Visibility = Visibility.Collapsed;
        ApiConfirmProceedButton.IsEnabled = false;
    }

    private async Task LoadApiConfirmModelsAsync(Border card, int gen)
    {
        var stars = ReadModelStars(card);
        var custom = GetCustomModels(card);
        var official = new List<string>();
        var (url, key, _) = GetApiEntryFields(card);

        if (!string.IsNullOrWhiteSpace(url) && !string.IsNullOrWhiteSpace(key))
        {
            try
            {
                var report = await ApiProbeService.ProbeAsync(url, key, recordActivity: false);
                if (gen != _apiConfirmModelGen || !ReferenceEquals(_apiConfirmCard, card) || ApiConfirmOverlay.Visibility != Visibility.Visible) return;
                if (report.Status == ApiProbeStatus.Success && report.Models.Length > 0)
                    official.AddRange(report.Models
                        .Select(model => (model ?? "").Trim())
                        .Where(model => model.Length > 0)
                        .Distinct(StringComparer.Ordinal));
            }
            catch
            {

            }
        }

        if (gen != _apiConfirmModelGen || !ReferenceEquals(_apiConfirmCard, card) || ApiConfirmOverlay.Visibility != Visibility.Visible) return;

        var sortedOfficial = official
            .OrderByDescending(id => stars.Official.Contains(id))
            .ThenBy(id => id, StringComparer.OrdinalIgnoreCase)
            .ToList();


        foreach (var id in sortedOfficial.Take(200)) AddApiConfirmChip(id, custom: false);
        foreach (var id in custom) AddApiConfirmChip(id, custom: true);

        if (_apiConfirmChips.Count == 0)
        {
            ApiConfirmModelStatus.Visibility = Visibility.Collapsed;
            ApiConfirmModelScroll.Visibility = Visibility.Collapsed;
            ApiConfirmModelEmptyText.Text = App.GetString("Memo_ApiConfirm_NoModels");
            ApiConfirmModelEmptyText.Visibility = Visibility.Visible;


            ApiConfirmProceedButton.IsEnabled = true;
            return;
        }

        if (official.Count == 0 && custom.Count > 0)
        {
            ApiConfirmModelStatus.Text = App.GetString("Memo_ApiConfirm_OfficialMissing");
            ApiConfirmModelStatus.Visibility = Visibility.Visible;
        }
        else ApiConfirmModelStatus.Visibility = Visibility.Collapsed;

        var defaultChip = _apiConfirmChips.FirstOrDefault(item => !item.Custom && stars.Official.Contains(item.Id));
        if (defaultChip.Chip == null)
            defaultChip = _apiConfirmChips.FirstOrDefault(item => item.Custom && stars.Custom.Contains(item.Id));
        if (defaultChip.Chip == null)
            defaultChip = _apiConfirmChips.FirstOrDefault(item => !item.Custom);
        if (defaultChip.Chip == null) defaultChip = _apiConfirmChips[0];
        SelectApiConfirmChip(defaultChip.Chip);
        ApiConfirmProceedButton.IsEnabled = true;
    }

    private void AddApiConfirmChip(string id, bool custom)
    {
        var label = new TextBlock
        {
            Text = (custom ? App.GetString("Memo_ApiConfirm_CustomPrefix") : "") + id,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 300,
            VerticalAlignment = VerticalAlignment.Center
        };
        var chip = new ToggleButton
        {
            Style = (Style)Application.Current.Resources["NovaraChipToggleStyle"],
            Content = label,
            IsChecked = false,
            Tag = id
        };
        ApplyApiConfirmChipVisual(chip);
        chip.Click += (_, _) =>
        {
            if (chip.IsChecked != true) chip.IsChecked = true;
            SelectApiConfirmChip(chip);
        };
        _apiConfirmChips.Add((id, chip, custom));
        ApiConfirmModelChipsPanel.Children.Add(chip);
    }

    private void SelectApiConfirmChip(ToggleButton selected)
    {
        foreach (var item in _apiConfirmChips)
        {
            item.Chip.IsChecked = ReferenceEquals(item.Chip, selected);
            ApplyApiConfirmChipVisual(item.Chip);
        }
    }

    private static void ApplyApiConfirmChipVisual(ToggleButton chip)
    {
        var selected = chip.IsChecked == true;
        chip.Background = selected ? App.GetBrush("AppOutlineHoverTintBrush") : null;
        chip.BorderBrush = selected ? App.GetBrush("AppPrimaryButtonBrush") : null;
        if (chip.Content is TextBlock label)
            label.Foreground = selected ? App.GetBrush("AppPrimaryButtonBrush") : App.GetBrush("AppTextPrimaryBrush");
    }

    private string GetSelectedApiConfirmModel()
        => _apiConfirmChips.FirstOrDefault(item => item.Chip.IsChecked == true).Id ?? "";

    private void ShowApiConfirmOverlay(System.Action onProceed, string? desc = null)
    {
        _apiConfirmProceed = onProceed;
        _apiConfirmHiding = false;
        ApiConfirmDescText.Text = desc ?? App.GetString("Memo_ApiConfirm_Desc");
        ApiConfirmDialogTransform.ScaleX = 0.94; ApiConfirmDialogTransform.ScaleY = 0.94; ApiConfirmDialogTransform.TranslateY = 24;
        ApiConfirmDialog.Opacity = 0; ApiConfirmScrim.Opacity = 0;
        ApiConfirmOverlay.Visibility = Visibility.Visible; DialogUi.RegisterDialogClamp(MemoRoot, _dialogMap, ApiConfirmOverlay, ApiConfirmDialog, _dialogWidthFit);
        DialogDepth.VeilShow();
        var sb = new Storyboard();
        var si = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(250) };
        Storyboard.SetTarget(si, ApiConfirmScrim); Storyboard.SetTargetProperty(si, "Opacity"); sb.Children.Add(si);
        var di = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(300) };
        Storyboard.SetTarget(di, ApiConfirmDialog); Storyboard.SetTargetProperty(di, "Opacity"); sb.Children.Add(di);
        Motion.AddDialogShowTransform(sb, ApiConfirmDialogTransform);
        sb.Begin();
    }

    private void HideApiConfirmOverlay()
    {

        if (_apiConfirmHiding) return;
        _apiConfirmHiding = true;
        _apiConfirmModelGen++;
        _apiConfirmProceed = null;
        _apiConfirmCard = null;
        var sb = new Storyboard();
        var so = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(so, ApiConfirmScrim); Storyboard.SetTargetProperty(so, "Opacity"); sb.Children.Add(so);
        var d = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(d, ApiConfirmDialog); Storyboard.SetTargetProperty(d, "Opacity"); sb.Children.Add(d);
        Motion.AddDialogHideTransform(sb, ApiConfirmDialogTransform);
        sb.Completed -= OnApiConfirmHideCompleted;
        sb.Completed += OnApiConfirmHideCompleted;
        DialogDepth.VeilHide();
        sb.Begin();
    }

    private void OnApiConfirmHideCompleted(object? sender, object e) { ApiConfirmOverlay.Visibility = Visibility.Collapsed; _apiConfirmHiding = false; }

    private void ApiConfirmProceedButton_Click(object sender, RoutedEventArgs e)
    {
        if (_apiConfirmHiding) return;
        var action = _apiConfirmProceed;
        HideApiConfirmOverlay();
        action?.Invoke();
    }
    private void ApiConfirmCancelButton_Click(object sender, RoutedEventArgs e) => HideApiConfirmOverlay();
    private void ApiConfirmCloseButton_Click(object sender, RoutedEventArgs e) => HideApiConfirmOverlay();
    private void ApiConfirmScrim_Tapped(object sender, TappedRoutedEventArgs e) { if (ReferenceEquals(e.OriginalSource, ApiConfirmScrim)) HideApiConfirmOverlay(); }





    private async void ShowRelayProbeConfirm(Border card)
    {
        var (url, key, _) = GetApiEntryFields(card);


        _relayProbeUrl = url; _relayProbeKey = key; _relayProbeModel = "";

        RelayProbeReportRows.Children.Clear();
        if (string.IsNullOrWhiteSpace(url))
        {
            SetRelayProbeResultState(App.GetString("Memo_Api_MissingUrl_Title"), App.GetString("Memo_Api_MissingUrl_Desc"), "fail", canRetest: false);
            ShowRelayProbeResult();
            return;
        }
        if (string.IsNullOrWhiteSpace(key))
        {
            SetRelayProbeResultState(App.GetString("Memo_Api_MissingKey_Title"), App.GetString("Memo_Api_MissingKey_Desc"), "fail", canRetest: false);
            ShowRelayProbeResult();
            return;
        }
        bool local = url.Contains("localhost", StringComparison.OrdinalIgnoreCase) || url.Contains("127.0.0.1", StringComparison.OrdinalIgnoreCase);
        await ShowApiConfirmWithModelsAsync(card, model => StartRelayProbe(url, key, model), local ? App.GetString("Memo_RelayProbe_Localhost") : null);
    }

    private void StartRelayProbe(string url, string key, string model)
    {
        _relayProbeUrl = url; _relayProbeKey = key; _relayProbeModel = model;
        RelayProbeReportRows.Children.Clear();
        RelayProbeRunningTitleText.Text = App.GetString("Memo_RelayProbe_Checking");
        RelayProbeRunningHintText.Text = App.GetString("Memo_RelayProbe_CheckingHint");
        RelayProbeRunningTitleText.Foreground = App.GetBrush("AppTextPrimaryBrush");
        ShowRelayProbeRunning();
        StartRelayProbePulse();
        _ = RunRelayProbeAsync(url, key, model);
    }

    private async Task RunRelayProbeAsync(string url, string key, string model)
    {
        System.Threading.CancellationTokenSource? myCts = null;
        try
        {
            _relayProbeCts?.Cancel();
            _relayProbeCts?.Dispose();
            _relayProbeCts = myCts = new System.Threading.CancellationTokenSource();
            var ct = myCts.Token;

            App.ShowToast(App.GetString("NetActivity_Active") + " " + Novara.Services.NetworkActivityService.ExtractHost(url));
            var report = await Novara.Services.RelayProbeService.ProbeAsync(url, key, model, ct);
            if (ct.IsCancellationRequested) return;
            try { Novara.Services.ApiProbeHistoryLog.RecordRelay(Novara.Services.NetworkActivityService.ExtractHost(url), report.Verdict, "score=" + report.Score.ToString("0") + ";seed=" + report.Seed + (report.Detail == "rate-limited" ? ";incomplete=rate-limited" : "")); } catch { }
            ApplyRelayProbeReport(report);
        }
        catch (System.OperationCanceledException) when (myCts?.IsCancellationRequested == true)
        {

            if (ReferenceEquals(_relayProbeCts, myCts)) StopRelayProbePulse();
        }
        catch (Exception ex)
        {
            StopRelayProbePulse();
            System.Diagnostics.Debug.WriteLine($"中转站探针异常: {ex}");
            try { Novara.Services.ApiProbeHistoryLog.RecordRelayFailure(Novara.Services.NetworkActivityService.ExtractHost(url), "exception"); } catch { }
            try
            {
                HideRelayProbeRunningImmediate();
                SetRelayProbeResultState(App.GetString("Memo_Api_ProbeFail_Title"), App.GetString("Memo_Api_ProbeException_Desc"), "fail");
                ShowRelayProbeResult();
            }
            catch { }
        }
    }

    private void ApplyRelayProbeReport(Novara.Services.RelayProbeReport report)
    {
        StopRelayProbePulse();
        HideRelayProbeRunningImmediate();
        RelayProbeReportRows.Children.Clear();
        string ItemLabel(string key) => key switch
        {
            "identity" => App.GetString("Memo_RelayProbe_Item_Identity"),
            "benchmark" => App.GetString("Memo_RelayProbe_Item_Benchmark"),
            "format" => App.GetString("Memo_RelayProbe_Item_Format"),
            "billing" => App.GetString("Memo_RelayProbe_Item_Billing"),
            "tool" => App.GetString("Memo_RelayProbe_Item_Tool"),
            "injection" => App.GetString("Memo_RelayProbe_Item_Injection"),
            "poisoning" => App.GetString("Memo_RelayProbe_Item_Poisoning"),
            _ => App.GetString("Memo_RelayProbe_Item_Truncation"),
        };
        void AddProbe(Novara.Services.ProbeResult p)
        {
            var (color, glyph) = p.Verdict switch
            {
                Novara.Services.ProbeVerdict.Pass => (Color.FromArgb(0xFF, 0x4C, 0xAF, 0x50), "\uE73E"),
                Novara.Services.ProbeVerdict.Warn => (Color.FromArgb(0xFF, 0xFF, 0xB3, 0x00), "\uE7BA"),
                Novara.Services.ProbeVerdict.Fail => (((SolidColorBrush)App.GetBrush("AppDangerTextBrush")).Color, "\uE783"),
                _ => (Color.FromArgb(0xFF, 0x90, 0x90, 0x90), "\uE72A"),
            };


            var rowBorder = new Border
            {
                BorderBrush = App.GetBrush("AppBorderBrush"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 8, 0, 8)
            };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var name = new TextBlock { Text = ItemLabel(p.Key), FontSize = 12, Foreground = App.GetBrush("AppTextPrimaryBrush"), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(name, 0);
            grid.Children.Add(name);
            var resultCell = new Grid { Margin = new Thickness(16, 0, 0, 0) };
            resultCell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            resultCell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            resultCell.Children.Add(new FontIcon { Glyph = glyph, FontSize = 14, Foreground = new SolidColorBrush(color), VerticalAlignment = VerticalAlignment.Center });
            var valueText = new TextBlock
            {
                Text = p.Evidence ?? "",
                FontSize = 11,
                Foreground = App.GetBrush("AppTextTertiaryBrush"),
                TextWrapping = TextWrapping.Wrap,
                MaxLines = 2,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };

            if (!string.IsNullOrEmpty(p.Evidence)) Microsoft.UI.Xaml.Controls.ToolTipService.SetToolTip(valueText, p.Evidence);
            Grid.SetColumn(valueText, 1);
            resultCell.Children.Add(valueText);
            Grid.SetColumn(resultCell, 1);
            grid.Children.Add(resultCell);
            rowBorder.Child = grid;
            RelayProbeReportRows.Children.Add(rowBorder);
        }


        if (report.Verdict != "unsupported")
            foreach (var p in report.Probes) AddProbe(p);

        if (RelayProbeReportRows.Children.Count > 0 && RelayProbeReportRows.Children[^1] is Border lastRow)
            lastRow.BorderThickness = new Thickness(0);

        string verdictText = report.Verdict switch
        {
            "trusted" => App.GetString("Memo_RelayProbe_Verdict_Trusted"),
            "mostly-trusted" => App.GetString("Memo_RelayProbe_Verdict_MostlyTrusted"),
            "suspicious" => App.GetString("Memo_RelayProbe_Verdict_Suspicious"),
            "high-risk" => App.GetString("Memo_RelayProbe_Verdict_HighRisk"),
            "offline" => App.GetString("Memo_RelayProbe_Verdict_Offline"),
            "unsupported" => App.GetString("Memo_RelayProbe_Verdict_Unsupported"),
            _ => App.GetString("Memo_RelayProbe_Verdict_Unknown"),
        };
        var verdictColor = report.Verdict switch
        {
            "trusted" => Color.FromArgb(0xFF, 0x4C, 0xAF, 0x50),
            "mostly-trusted" => Color.FromArgb(0xFF, 0x8B, 0xC3, 0x4A),
            "suspicious" => Color.FromArgb(0xFF, 0xFF, 0xB3, 0x00),
            "high-risk" => ((SolidColorBrush)App.GetBrush("AppDangerTextBrush")).Color,
            _ => Color.FromArgb(0xFF, 0x90, 0x90, 0x90),
        };
        RelayProbeResultVerdictText.Text = verdictText;
        RelayProbeResultVerdictText.Foreground = new SolidColorBrush(verdictColor);

        RelayProbeRetestButton.Visibility = report.Verdict == "unsupported" ? Visibility.Collapsed : Visibility.Visible;

        var statusSb = new System.Text.StringBuilder();

        if (report.Reachable && report.Verdict != "unsupported" && report.Detail != "rate-limited" && report.Verdict != "unknown")
            statusSb.Append(App.GetString("Memo_RelayProbe_Score")).Append("：").Append(report.Score.ToString("0"))
                    .Append("　").Append(App.GetString("Memo_RelayProbe_TokenConsumed")).Append("：").Append(report.TokensConsumed);
        if (!string.IsNullOrEmpty(report.Model))
            statusSb.Append('\n').Append(App.GetString("Memo_Api_DetailModels")).Append("：").Append(report.Model);
        if (!string.IsNullOrEmpty(report.SuspectModel))
            statusSb.Append('\n').Append(string.Format(App.GetString("Memo_RelayProbe_Suspect"), TruncateDetail(report.SuspectModel)));
        if (report.Detail == "unsupported-model")
            statusSb.Append('\n').Append(App.GetString("Memo_RelayProbe_UnsupportedDetail"));
        else if (report.Detail == "rate-limited")
            statusSb.Append('\n').Append(App.GetString("Memo_RelayProbe_RateLimited"));
        else if ((!report.Reachable || report.Verdict == "unknown") && !string.IsNullOrEmpty(report.Detail))
            statusSb.Append('\n').Append(TruncateDetail(report.Detail));
        RelayProbeResultStatusText.Text = statusSb.ToString();
        RelayProbeReportHeader.Visibility = RelayProbeReportRows.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowRelayProbeResult();
    }


    private void SetRelayProbeResultState(string title, string detail, string kind, bool canRetest = true)
    {

        RelayProbeReportHeader.Visibility = Visibility.Collapsed;
        RelayProbeResultVerdictText.Text = title;
        RelayProbeResultStatusText.Text = detail;
        RelayProbeResultVerdictText.Foreground = kind == "fail"
            ? App.GetBrush("AppDangerTextBrush")
            : App.GetBrush("AppTextPrimaryBrush");


        RelayProbeRetestButton.Visibility = canRetest ? Visibility.Visible : Visibility.Collapsed;
    }



    private static Storyboard CreateTitlePulse(TextBlock target)
    {
        var sb = new Storyboard();
        var anim = new DoubleAnimation
        {
            From = 1.0, To = 0.4,
            Duration = TimeSpan.FromMilliseconds(750),
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
        };
        Storyboard.SetTarget(anim, target);
        Storyboard.SetTargetProperty(anim, "Opacity");
        sb.Children.Add(anim);
        return sb;
    }

    private void StartRelayProbePulse() { _relayProbePulse?.Stop(); _relayProbePulse = CreateTitlePulse(RelayProbeRunningTitleText); _relayProbePulse.Begin(); }

    private void StopRelayProbePulse()
    {
        _relayProbePulse?.Stop();
        _relayProbePulse = null;
        RelayProbeRunningTitleText.Opacity = 1.0;
    }

    private void StartApiCheckPulse() { _apiCheckPulse?.Stop(); _apiCheckPulse = CreateTitlePulse(ApiCheckStatusText); _apiCheckPulse.Begin(); }

    private void StopApiCheckPulse()
    {
        _apiCheckPulse?.Stop();
        _apiCheckPulse = null;
        ApiCheckStatusText.Opacity = 1.0;
    }

    private void StartApiDiagPulse() { _apiDiagPulse?.Stop(); _apiDiagPulse = CreateTitlePulse(ApiDiagStatusText); _apiDiagPulse.Begin(); }

    private void StopApiDiagPulse()
    {
        _apiDiagPulse?.Stop();
        _apiDiagPulse = null;
        ApiDiagStatusText.Opacity = 1.0;
    }



    private void ShowRelayProbeRunning()
    {
        RefreshRelayProbeDatasetUi();
        _relayProbeRunningHideGen++;
        var continueChain = _relayProbeVeilHeld;
        RelayProbeRunningTransform.ScaleX = 0.94; RelayProbeRunningTransform.ScaleY = 0.94; RelayProbeRunningTransform.TranslateY = 24;
        RelayProbeRunningDialog.Opacity = 0; RelayProbeRunningScrim.Opacity = continueChain ? 1 : 0;
        RelayProbeRunningOverlay.Visibility = Visibility.Visible; DialogUi.RegisterDialogClamp(MemoRoot, _dialogMap, RelayProbeRunningOverlay, RelayProbeRunningDialog, _dialogWidthFit);
        HoldRelayProbeVeil();
        var sb = new Storyboard();


        if (!continueChain)
        {
            var si = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(250) };
            Storyboard.SetTarget(si, RelayProbeRunningScrim); Storyboard.SetTargetProperty(si, "Opacity"); sb.Children.Add(si);
        }
        var di = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(300) };
        Storyboard.SetTarget(di, RelayProbeRunningDialog); Storyboard.SetTargetProperty(di, "Opacity"); sb.Children.Add(di);
        Motion.AddDialogShowTransform(sb, RelayProbeRunningTransform);
        sb.Begin();
    }

    private void ReclampVisibleDialogs()
        => DialogUi.ReclampVisibleDialogs(MemoRoot, _dialogMap, _dialogScrollFit, _dialogWidthFit);


    private void ShowRelayProbeResult()
    {
        _relayProbeResultHideGen++;
        var continueChain = _relayProbeVeilHeld;
        DialogUi.RegisterDialogClamp(MemoRoot, _dialogMap, RelayProbeResultOverlay, RelayProbeResultDialog, _dialogWidthFit);

        RelayProbeResultTransform.ScaleX = 0.94; RelayProbeResultTransform.ScaleY = 0.94; RelayProbeResultTransform.TranslateY = 24;
        RelayProbeResultDialog.Opacity = 0; RelayProbeResultScrim.Opacity = continueChain ? 1 : 0;
        RelayProbeResultOverlay.Visibility = Visibility.Visible;
        HoldRelayProbeVeil();
        var sb = new Storyboard();

        if (!continueChain)
        {
            var si = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(250) };
            Storyboard.SetTarget(si, RelayProbeResultScrim); Storyboard.SetTargetProperty(si, "Opacity"); sb.Children.Add(si);
        }
        var di = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(300) };
        Storyboard.SetTarget(di, RelayProbeResultDialog); Storyboard.SetTargetProperty(di, "Opacity"); sb.Children.Add(di);
        Motion.AddDialogShowTransform(sb, RelayProbeResultTransform);
        sb.Begin();
    }



    private void HoldRelayProbeVeil()
    {
        if (_relayProbeVeilHeld) return;
        DialogDepth.VeilShow();
        _relayProbeVeilHeld = true;
    }


    private void HideRelayProbeRunningImmediate()
    {
        StopRelayProbePulse();
        RelayProbeRunningOverlay.Visibility = Visibility.Collapsed;
    }

    private void HideRelayProbeRunning()
    {
        var hideGen = _relayProbeRunningHideGen;
        StopRelayProbePulse();
        _relayProbeCts?.Cancel();
        _relayProbeCts?.Dispose();
        _relayProbeCts = null;
        var sb = new Storyboard();
        var so = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(so, RelayProbeRunningScrim); Storyboard.SetTargetProperty(so, "Opacity"); sb.Children.Add(so);
        var d = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(d, RelayProbeRunningDialog); Storyboard.SetTargetProperty(d, "Opacity"); sb.Children.Add(d);
        Motion.AddDialogHideTransform(sb, RelayProbeRunningTransform);
        sb.Completed += (_, _) => OnRelayProbeRunningHideCompleted(hideGen);
        ReleaseRelayProbeVeil();
        sb.Begin();
    }

    private void OnRelayProbeRunningHideCompleted(int hideGen)
    {
        if (hideGen != _relayProbeRunningHideGen) return;
        RelayProbeRunningOverlay.Visibility = Visibility.Collapsed;
    }

    private void HideRelayProbeResult()
    {
        var hideGen = _relayProbeResultHideGen;
        var sb = new Storyboard();
        var so = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(so, RelayProbeResultScrim); Storyboard.SetTargetProperty(so, "Opacity"); sb.Children.Add(so);
        var d = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(d, RelayProbeResultDialog); Storyboard.SetTargetProperty(d, "Opacity"); sb.Children.Add(d);
        Motion.AddDialogHideTransform(sb, RelayProbeResultTransform);
        sb.Completed += (_, _) => OnRelayProbeResultHideCompleted(hideGen);
        ReleaseRelayProbeVeil();
        sb.Begin();
    }

    private void OnRelayProbeResultHideCompleted(int hideGen)
    {
        if (hideGen != _relayProbeResultHideGen) return;
        RelayProbeResultOverlay.Visibility = Visibility.Collapsed;
    }


    private void HideRelayProbeResultImmediate()
    {
        RelayProbeResultOverlay.Visibility = Visibility.Collapsed;
    }

    private void ReleaseRelayProbeVeil()
    {
        if (!_relayProbeVeilHeld) return;
        DialogDepth.VeilHide();
        _relayProbeVeilHeld = false;
    }

    private void RelayProbeRunningCloseButton_Click(object sender, RoutedEventArgs e) => HideRelayProbeRunning();
    private void RelayProbeRunningScrim_Tapped(object sender, TappedRoutedEventArgs e) { if (ReferenceEquals(e.OriginalSource, RelayProbeRunningScrim)) HideRelayProbeRunning(); }
    private void RelayProbeResultCloseButton_Click(object sender, RoutedEventArgs e) => HideRelayProbeResult();
    private void RelayProbeResultScrim_Tapped(object sender, TappedRoutedEventArgs e) { if (ReferenceEquals(e.OriginalSource, RelayProbeResultScrim)) HideRelayProbeResult(); }


    private void RelayProbeRetestButton_Click(object sender, RoutedEventArgs e)
    {
        string url = _relayProbeUrl, key = _relayProbeKey, model = _relayProbeModel;
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(model)) return;
        HideRelayProbeResultImmediate();
        StartRelayProbe(url, key, model);
    }

    private async void RelayProbeLoadDatasetButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = FilePicker.PickFile("*.json");
            if (path == null) return;

            var json = System.IO.File.ReadAllText(path);
            if (!Novara.Services.ProbeDataSetLoader.TryParse(json, out var parsed, out var error))
            {
                App.ShowToast(App.GetString("Memo_RelayProbe_LoadDataset") + "：" + error, ToastTone.Error);
                return;
            }


            var officialVersion = Novara.Services.ProbeDataSetLoader.LoadWithInfo().OfficialVersion;


            var dest = Novara.Services.ProbeDataSetLoader.UserDataSetPath;




            var srcFull = System.IO.Path.GetFullPath(path);
            var destFull = System.IO.Path.GetFullPath(dest);
            if (!string.Equals(srcFull, destFull, System.StringComparison.OrdinalIgnoreCase))
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(dest)!);
                System.IO.File.Copy(path, dest, overwrite: true);
            }





            if (await MainWindow.FlushPendingEditorForRestartAsync())
            {
                App.ShowToast(App.GetString("Common_Restart_EditorDirty"), ToastTone.Error);
                return;
            }


            if (App.Store is { } store && !store.SaveSync())
            {
                App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
                return;
            }
            var message = parsed!.Version < officialVersion
                ? string.Format(App.GetString("Memo_RelayProbe_ImportLower"), parsed.Version, officialVersion)
                : App.GetString("Memo_RelayProbe_LoadedRestart");
            await RestartForDatasetAsync(message);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"加载探针数据集失败: {ex}");

            try { App.ShowToast(App.GetString("Memo_RelayProbe_LoadDataset") + "：" + ex.Message, ToastTone.Error); }
            catch { }
        }
    }



    private async System.Threading.Tasks.Task RestartForDatasetAsync(string successMessage)
    {
        App.ShowToast(successMessage, ToastTone.Success);
        await System.Threading.Tasks.Task.Delay(800);


        var restartOutcome = MainWindow.RestartNow();
        if (restartOutcome != MainWindow.RestartOutcome.Ok)
            App.ShowToast(restartOutcome == MainWindow.RestartOutcome.EditorDirty
                ? App.GetString("Common_Restart_EditorDirty")
                : App.GetString("Common_Toast_Failed"), ToastTone.Error);
    }




    private async System.Threading.Tasks.Task<bool> TryPrepareDatasetRestartAsync()
    {
        if (await MainWindow.FlushPendingEditorForRestartAsync())
        {
            App.ShowToast(App.GetString("Common_Restart_EditorDirty"), ToastTone.Error);
            return false;
        }
        if (App.Store is { } store && !store.SaveSync())
        {
            App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
            return false;
        }
        return true;
    }



    private async void RelayProbeSwitchOfficialButton_Click(object sender, RoutedEventArgs e)
    {

        if (!await TryPrepareDatasetRestartAsync()) return;
        if (!Novara.Services.ProbeDataSetLoader.TrySwitchToOfficial(out var error))
        {
            App.ShowToast(string.Format(App.GetString("Memo_RelayProbe_DatasetSwitchFailed"), error), ToastTone.Error);
            return;
        }
        await RestartForDatasetAsync(App.GetString("Memo_RelayProbe_SwitchedRestart"));
    }

    private async void RelayProbeSwitchBackButton_Click(object sender, RoutedEventArgs e)
    {

        if (!await TryPrepareDatasetRestartAsync()) return;
        if (!Novara.Services.ProbeDataSetLoader.TrySwitchBackToCustom(out var error))
        {
            App.ShowToast(string.Format(App.GetString("Memo_RelayProbe_DatasetSwitchFailed"), error), ToastTone.Error);
            return;
        }
        await RestartForDatasetAsync(App.GetString("Memo_RelayProbe_SwitchedRestart"));
    }



    private async void RefreshRelayProbeDatasetUi()
    {


        Novara.Services.ProbeDataSetLoadResult info;
        try { info = await System.Threading.Tasks.Task.Run(() => Novara.Services.ProbeDataSetLoader.LoadWithInfo()); }
        catch { return; }
        var text = info.Source switch
        {
            "user" => string.Format(App.GetString("Memo_RelayProbe_DatasetCurrentUser"), info.DataSet.Version, info.OfficialVersion),
            "shipped" => string.Format(App.GetString("Memo_RelayProbe_DatasetCurrentOfficial"), info.DataSet.Version),
            _ => string.Format(App.GetString("Memo_RelayProbe_DatasetCurrentBuiltin"), info.DataSet.Version),
        };
        if (!string.IsNullOrEmpty(info.Error))
        {


            var reason = info.Error.Length <= 160 ? info.Error : info.Error[..160] + "…";
            text += "\n" + string.Format(App.GetString("Memo_RelayProbe_DatasetInvalid"), info.DataSet.Version, reason);
        }
        RelayProbeDatasetStatusText.Text = text;
        var canSwitchOfficial = info.Source == "user";
        var canSwitchBack = info.Source != "user" && Novara.Services.ProbeDataSetLoader.HasUserBackup;
        RelayProbeSwitchOfficialButton.Visibility = canSwitchOfficial ? Visibility.Visible : Visibility.Collapsed;
        RelayProbeSwitchBackButton.Visibility = canSwitchBack ? Visibility.Visible : Visibility.Collapsed;

        RelayProbeDatasetSwitchPanel.Visibility = canSwitchOfficial || canSwitchBack ? Visibility.Visible : Visibility.Collapsed;
    }




    private void RelayProbeDatasetGuide_Click(Microsoft.UI.Xaml.Documents.Hyperlink sender, Microsoft.UI.Xaml.Documents.HyperlinkClickEventArgs args)
    {
        var lang = App.CurrentLanguage.StartsWith("zh") ? "zh" : "en";
        OpenWebsite("https://www.novara.xin/help/probe.html?lang=" + lang);
    }

    private void ShowApiProtocolDialog()
    {
        _selectedApiProtocol = _apiCheckCard != null && _apiProtocols.TryGetValue(_apiCheckCard, out var p) ? p : "Bearer";
        UpdateApiProtocolButton();
        ApiProtocolDialogTransform.ScaleX = 0.94; ApiProtocolDialogTransform.ScaleY = 0.94; ApiProtocolDialogTransform.TranslateY = 24;
        ApiProtocolDialog.Opacity = 0; ApiProtocolScrim.Opacity = 0;
        ApiProtocolOverlay.Visibility = Visibility.Visible; DialogUi.RegisterDialogClamp(MemoRoot, _dialogMap, ApiProtocolOverlay, ApiProtocolDialog, _dialogWidthFit);
        DialogDepth.VeilShow();
        var sb = new Storyboard();
        var si = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(250) };
        Storyboard.SetTarget(si, ApiProtocolScrim); Storyboard.SetTargetProperty(si, "Opacity"); sb.Children.Add(si);
        var di = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(300) };
        Storyboard.SetTarget(di, ApiProtocolDialog); Storyboard.SetTargetProperty(di, "Opacity"); sb.Children.Add(di);
        foreach (var (val, prop) in new[] { (1.0, "ScaleX"), (1.0, "ScaleY"), (0.0, "TranslateY") })
        {
            sb.Children.Add(Motion.Eased(val, Motion.DlgIn, Motion.Decelerate, ApiProtocolDialogTransform, prop));
        }
        sb.Begin();
    }

    private void HideApiProtocolDialog()
    {
        var sb = new Storyboard();
        var so = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(so, ApiProtocolScrim); Storyboard.SetTargetProperty(so, "Opacity"); sb.Children.Add(so);
        var d = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(d, ApiProtocolDialog); Storyboard.SetTargetProperty(d, "Opacity"); sb.Children.Add(d);
        Motion.AddDialogHideTransform(sb, ApiProtocolDialogTransform);
        sb.Completed -= OnApiProtocolHideCompleted;
        sb.Completed += OnApiProtocolHideCompleted;
        DialogDepth.VeilHide();
        sb.Begin();
    }

    private void OnApiProtocolHideCompleted(object? sender, object e) { ApiProtocolOverlay.Visibility = Visibility.Collapsed; }

    private void ApiProtocolCloseButton_Click(object sender, RoutedEventArgs e) => HideApiProtocolDialog();
    private void ApiCancelButton_Click(object sender, RoutedEventArgs e) => HideApiProtocolDialog();
    private void ApiProtocolScrim_Tapped(object sender, TappedRoutedEventArgs e) { if (ReferenceEquals(e.OriginalSource, ApiProtocolScrim)) HideApiProtocolDialog(); }

    private void ApiProtocolButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout { MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"] };
        void Add(string label, string mode)
        {
            var item = new MenuFlyoutItem
            {
                Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
                Text = label,
                Icon = _selectedApiProtocol == mode ? new FontIcon { Glyph = "\uE73E" } : null
            };
            item.Click += (_, _) => { _selectedApiProtocol = mode; UpdateApiProtocolButton(); };
            menu.Items.Add(item);
        }
        Add(App.GetString("Memo_Api_ProtocolBearer"), "Bearer");
        Add(App.GetString("Memo_Api_ProtocolCompat"), "NoBearer");
        Add(App.GetString("Memo_Api_ProtocolRaw"), "Raw");
        menu.ShowAt(ApiProtocolButton, new Point(0, ApiProtocolButton.ActualHeight + 4));
    }

    private void UpdateApiProtocolButton()
    {
        ApiProtocolButtonText.Text = _selectedApiProtocol switch
        {
            "NoBearer" => App.GetString("Memo_Api_ProtocolCompat"),
            "Raw" => App.GetString("Memo_Api_ProtocolRaw"),
            _ => App.GetString("Memo_Api_ProtocolBearer")
        };
        bool raw = _selectedApiProtocol == "Raw";
        ApiRetryButton.IsEnabled = !raw;
        ApiRawHint.Visibility = raw ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void ApiRetryButton_Click(object sender, RoutedEventArgs e)
    {
        System.Threading.CancellationTokenSource? myCts = null;
        string url = ""; string key = "";
        try
        {
            HideApiProtocolDialog();
            if (_apiCheckCard == null || !_entryData.TryGetValue(_apiCheckCard, out var d)) return;
            foreach (var f in d.fields)
            {
                if (f.Item1 == "URL") url = f.Item2.Trim();
                else if (f.Item1 == "API Key") key = f.Item2.Trim();
            }
            if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(key))
            {

                BeginApiProbeUi(App.GetString("Memo_Api_CheckingManual"), string.Format(App.GetString("Memo_Api_CheckingWith"), ApiProtocolButtonText.Text));
                SetApiCheckState("fail",
                    App.GetString(string.IsNullOrWhiteSpace(url) ? "Memo_Api_MissingUrl_Title" : "Memo_Api_MissingKey_Title"),
                    App.GetString(string.IsNullOrWhiteSpace(url) ? "Memo_Api_MissingUrl_Desc" : "Memo_Api_MissingKey_Desc"), true);
                return;
            }
            BeginApiProbeUi(App.GetString("Memo_Api_CheckingManual"), string.Format(App.GetString("Memo_Api_CheckingWith"), ApiProtocolButtonText.Text));
            _apiCheckCts?.Cancel();
            _apiCheckCts?.Dispose();
            myCts = new System.Threading.CancellationTokenSource();
            _apiCheckCts = myCts;
            var ct = myCts.Token;
            var report = await Novara.Services.ApiProbeService.ProbeWithProtocolAsync(url, key, _selectedApiProtocol, ct);
            if (ct.IsCancellationRequested) return;
            if (report.Status == Novara.Services.ApiProbeStatus.Success) SaveApiProtocol(_selectedApiProtocol);
            ApplyProbeReport(report);
        }
        catch (OperationCanceledException) when (myCts?.IsCancellationRequested == true)
        {

        }
        catch (Exception ex)
        {

            System.Diagnostics.Debug.WriteLine($"API 手动重试异常: {ex}");

            try { Novara.Services.ApiProbeHistoryLog.RecordProbe(Novara.Services.NetworkActivityService.ExtractHost(url), Novara.Services.ApiProbeStatus.NetworkError, -1, TruncateProbeDetail(ex.Message)); } catch { }
            try
            {
                ApiCheckReportRows.Children.Clear();
                ApiCheckReportPanel.Visibility = Visibility.Collapsed;
                ApiCheckStatusDetail.Text = "";
                SetApiCheckState("fail", App.GetString("Memo_Api_ProbeFail_Title"), App.GetString("Memo_Api_ProbeException_Desc"), true);
            }
            catch { }
        }
    }



    private void AttachCardDrag(Border card)
    {
        bool armed = false;
        bool moved = false;
        DispatcherTimer? timer = null;
        Point grabOffset = default;
        var pressWatch = new System.Diagnostics.Stopwatch();

        card.PointerPressed += (s, e) =>
        {
            if (_dragging) return;



            if (App.IsDescendantOfButton(e.OriginalSource as Microsoft.UI.Xaml.DependencyObject)) return;

            if (IsGroupContainer(card) && IsPressOnChildEntry(e.OriginalSource as Microsoft.UI.Xaml.DependencyObject, card)) return;
            var pt = e.GetCurrentPoint(card);
            if (pt.Properties.IsRightButtonPressed || !pt.Properties.IsLeftButtonPressed) return;
            grabOffset = pt.Position;
            var pointer = e.Pointer;
            armed = true; moved = false; _pressArmedCard = card;
            pressWatch.Restart();

            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(CardGesturePolicy.LongPressMs) };
            timer.Tick += (_, _) =>
            {
                timer.Stop(); timer = null;
                if (!armed || moved || _dragging || !card.IsLoaded) { armed = false; return; }
                armed = false;

                if (ReferenceEquals(card, _pinnedGroupCard) || _pinnedEntryCards.Contains(card)) return;
                _ = BeginDragAsync(card, grabOffset, pointer);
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
                if (CardGesturePolicy.ExceedsMoveTolerance(pt.Position.X - grabOffset.X, pt.Position.Y - grabOffset.Y))
                { moved = true; armed = false; timer?.Stop(); timer = null; }
            }
        };

        card.PointerReleased += (s, e) =>
        {
            bool wasDragging = _dragging && ReferenceEquals(_dragCard, card);
            if (wasDragging)
            {
                EndDrag();
            }
            else if (armed && CardGesturePolicy.IsClick(pressWatch.ElapsedMilliseconds, moved) && IsInHeaderHotZone(card, grabOffset))
            {
                OnCardHeaderClick(card);
            }
            armed = false; moved = false; timer?.Stop(); timer = null; pressWatch.Stop();
            _pressArmedCard = null;
        };
        card.PointerExited += (s, e) =>
        {
            if (_dragging) return;
            armed = false; timer?.Stop(); timer = null; _pressArmedCard = null;
        };
        card.PointerCanceled += (s, e) =>
        {
            if (_dragging && ReferenceEquals(_dragCard, card)) AbortDrag();
            armed = false; moved = false; timer?.Stop(); timer = null; _pressArmedCard = null;
        };
        card.PointerCaptureLost += (s, e) =>
        {
            if (_dragging && ReferenceEquals(_dragCard, card)) AbortDrag();
            armed = false; moved = false; timer?.Stop(); timer = null; _pressArmedCard = null;
        };
    }

    private bool IsGroupContainer(Border card)
        => _groupNameTexts.ContainsKey(card) || ReferenceEquals(card, _uncategorizedCard);

    private bool IsPressOnChildEntry(DependencyObject? source, Border owner)
    {
        for (var p = source; p != null && !ReferenceEquals(p, owner); p = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(p))
            if (p is Border b && !ReferenceEquals(b, owner) && _entryIds.ContainsKey(b)) return true;
        return false;
    }


    private static bool IsInHeaderHotZone(Border card, Point pressPoint)
    {
        if (card.Child is not Grid root || root.Children.Count == 0 || root.Children[0] is not FrameworkElement head) return false;
        double zone = card.Padding.Top + head.ActualHeight + card.Padding.Bottom;
        return pressPoint.Y >= -0.5 && pressPoint.Y <= zone + 0.5;
    }

    private void OnCardHeaderClick(Border card)
    {
        if (IsGroupContainer(card)) ToggleGroupCollapsed(card);
        else if (_entryIds.ContainsKey(card)) SetEntryExpanded(card, !GetEntryExpanded(card), animate: true);
    }

    private async System.Threading.Tasks.Task BeginDragAsync(Border card, Point grabOffset, Microsoft.UI.Xaml.Input.Pointer pointer)
    {
        if (_dragging || !card.IsLoaded) return;
        _dragging = true;
        _dragCard = card;
        _dragContainer = card.Parent as Panel;
        _grabOffset = grabOffset;
        _dropIndex = _dragOriginIndex = _dragContainer != null ? CountVisibleBeforeIn(card, _dragContainer) : 0;
        _dropCache = null; _dropCacheDirty = true;
        int gen = ++_dragGeneration;
        try { card.CapturePointer(pointer); } catch { }



        _dragGroupFolds = null; _dragEntryWasExpanded = null;
        if (IsGroupContainer(card))
        {
            _dragGroupFolds = new List<(Border card, bool collapsed)>();
            foreach (var child in GroupsContainer.Children)
                if (child is Border b && b.Visibility == Visibility.Visible && IsGroupContainer(b))
                {
                    _dragGroupFolds.Add((b, GetGroupCollapsedState(b)));
                    SetGroupCollapsedVisual(b, true, animate: true, durationMs: 220, arrowDelayMs: 20);
                }
        }
        else
        {
            _dragEntryWasExpanded = GetEntryExpanded(card);
            SetEntryExpandedVisual(card, false, animate: true);
        }

        await System.Threading.Tasks.Task.Delay(220);
        if (gen != _dragGeneration || !_dragging || !ReferenceEquals(_dragCard, card) || !card.IsLoaded) return;
        _dropCacheDirty = true;

        var rtb = new RenderTargetBitmap();
        try { await rtb.RenderAsync(card); } catch { }
        if (gen != _dragGeneration || !_dragging || !ReferenceEquals(_dragCard, card) || !card.IsLoaded) return;


        _grabOffset.Y = System.Math.Min(_grabOffset.Y, card.ActualHeight);

        try
        {
            var ghost = new Image
            {
                Source = rtb,
                Width = card.ActualWidth,
                Height = card.ActualHeight,
                Opacity = 0,
            };
            var pos = card.TransformToVisual(MemoRoot).TransformPoint(new Point(0, 0));
            _dragGhost = ghost;
            DragLayer.Children.Add(ghost);
            Canvas.SetLeft(ghost, pos.X);
            Canvas.SetTop(ghost, pos.Y);
            if (App.IsAnimationsEnabled)
            {
                var fade = new Storyboard();
                var op = new DoubleAnimation { From = 0, To = 0.92, Duration = TimeSpan.FromMilliseconds(80) };
                Storyboard.SetTarget(op, ghost);
                Storyboard.SetTargetProperty(op, "Opacity");
                fade.Children.Add(op); fade.Begin();
            }
            else ghost.Opacity = 0.92;
        }
        catch { _dragGhost = null; }


        App.StopCardEntrance(card);
        card.BorderBrush = new SolidColorBrush(PaperTheme.BrandColor);
        card.BorderThickness = new Thickness(2);
        card.Opacity = 0.35;


        if (card.RenderTransform is not TranslateTransform tt) { tt = new TranslateTransform(); card.RenderTransform = tt; }
        tt.X = 0; tt.Y = 0;
    }


    private void RestoreDragFolds(bool animate, Border? entryCard)
    {
        if (_dragGroupFolds != null)
        {
            foreach (var (c, collapsed) in _dragGroupFolds)
                if (GroupsContainer.Children.Contains(c) || ReferenceEquals(c, _uncategorizedCard))
                    SetGroupCollapsedVisual(c, collapsed, animate);
            _dragGroupFolds = null;
        }
        if (_dragEntryWasExpanded is bool wasExpanded && entryCard != null)
        {
            SetEntryExpandedVisual(entryCard, wasExpanded, animate);
            _dragEntryWasExpanded = null;
        }
    }

    private void AbortDrag()
    {
        if (!_dragging || _dragCard == null) return;
        var card = _dragCard;
        var container = _dragContainer;
        _dragCard = null; _dragContainer = null; _dragging = false; _dragGeneration++;
        if (_dragGhost != null) { DragLayer.Children.Remove(_dragGhost); _dragGhost = null; }
        if (_dropIndicator != null && container != null) { container.Children.Remove(_dropIndicator); _dropIndicator = null; }
        _dropCache = null;
        StopAutoScroll();
        card.BorderBrush = new SolidColorBrush(App.GetBrush("AppBorderBrush").Color);
        card.BorderThickness = new Thickness(1);
        card.Opacity = 1;
        RestoreDragFolds(animate: false, card);
        _pressArmedCard = null;
    }

    private void UpdateDrag(PointerRoutedEventArgs e)
    {
        if (_dragCard == null || _dragContainer == null) return;
        var pos = e.GetCurrentPoint(MemoRoot).Position;
        _lastPointerInRoot = pos;
        if (_dragGhost != null)
        {
            Canvas.SetLeft(_dragGhost, pos.X - _grabOffset.X);
            Canvas.SetTop(_dragGhost, pos.Y - _grabOffset.Y);
        }
        var ptInList = e.GetCurrentPoint(_dragContainer).Position;
        UpdateDropIndicator(ComputeDropIndex(ptInList));
        HandleAutoScroll(e);
    }

    private int ComputeDropIndex(Point ptInList)
    {
        if (_dragContainer == null) return 0;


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
        if (_dragContainer == null) { _dropCacheDirty = false; return; }
        foreach (var child in _dragContainer.Children)
        {
            if (ReferenceEquals(child, _dropIndicator)) continue;


            if (child is FrameworkElement fe && fe.Visibility == Visibility.Visible)
            {
                var top = fe.TransformToVisual(_dragContainer).TransformPoint(new Point(0, 0)).Y;
                _dropCache.Add((fe, top, fe.ActualHeight / 2));
            }
        }
        _dropCacheDirty = false;
    }

    private void UpdateDropIndicator(int index)
    {
        if (_dragContainer == null) return;


        int minIndex = 0;
        if (ReferenceEquals(_dragContainer, GroupsContainer))
        {


            bool topPinned =
                (_pinnedGroupCard != null && _dragContainer.Children.Contains(_pinnedGroupCard) && _pinnedGroupCard.Visibility == Visibility.Visible) ||
                (RegionPinnedEntryCard(_dragContainer) is Border tp && tp.Visibility == Visibility.Visible);
            if (topPinned) minIndex = 1;
        }
        else
        {

            if (RegionPinnedEntryCard(_dragContainer) is Border rp && rp.Visibility == Visibility.Visible) minIndex = 1;
        }
        index = Math.Max(index, minIndex);



        if (ReferenceEquals(_dragContainer, GroupsContainer)
            && _dragCard != null && _groupNameTexts.ContainsKey(_dragCard)
            && _uncategorizedCard != null && GroupsContainer.Children.Contains(_uncategorizedCard))
        {



            int uncatIdx = CountVisibleBeforeIn(_uncategorizedCard, GroupsContainer);
            index = Math.Min(index, uncatIdx);
        }


        if (index == _dragOriginIndex || index == _dragOriginIndex + 1)
        {
            if (_dropIndicator != null) { _dragContainer.Children.Remove(_dropIndicator); _dropIndicator = null; }
            _dropIndex = _dragOriginIndex;
            _dropCacheDirty = true;
            return;
        }

        if (_dropIndex == index && _dropIndicator != null) return;
        if (_dropIndicator != null) _dragContainer.Children.Remove(_dropIndicator);
        else _dropIndicator = CreateDropIndicator();


        _dragContainer.Children.Insert(InsertIndexAfterVisibleSlot(index, _dragContainer), _dropIndicator);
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
        var pt = e.GetCurrentPoint(MemoScrollViewer).Position;
        double topZone = 40, bottomZone = 40;
        int dir = 0;
        if (pt.Y < topZone) dir = -1;
        else if (pt.Y > MemoScrollViewer.ViewportHeight - bottomZone) dir = 1;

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
        if (_dragCard == null || _dragContainer == null || _autoScrollDir == 0) { StopAutoScroll(); return; }
        var newOffset = Math.Clamp(MemoScrollViewer.VerticalOffset + _autoScrollDir * 8, 0, MemoScrollViewer.ScrollableHeight);
        MemoScrollViewer.ChangeView(null, newOffset, null, true);

        if (++_autoScrollFrame < 3) return;
        _autoScrollFrame = 0;
        var ptInList = MemoRoot.TransformToVisual(_dragContainer).TransformPoint(_lastPointerInRoot);
        UpdateDropIndicator(ComputeDropIndex(ptInList));
    }

    private void EndDrag()
    {
        if (!_dragging || _dragCard == null) return;
        var card = _dragCard;
        var container = _dragContainer;
        _dragCard = null;
        _dragContainer = null;
        _dragging = false;
        _dragGeneration++;

        int dropIndex = _dropIndex;

        if (_dragGhost != null) { DragLayer.Children.Remove(_dragGhost); _dragGhost = null; }
        if (_dropIndicator != null && container != null) { container.Children.Remove(_dropIndicator); _dropIndicator = null; }
        _dropCache = null;
        StopAutoScroll();

        card.BorderBrush = new SolidColorBrush(App.GetBrush("AppBorderBrush").Color);
        card.BorderThickness = new Thickness(1);
        card.Opacity = 1;

        if (container == null)
        {
            RestoreDragFolds(animate: true, card);
            _pressArmedCard = null;
            return;
        }


        int curVisible = CountVisibleBeforeIn(card, container);
        int dst = dropIndex > curVisible ? dropIndex - 1 : dropIndex;
        if (dst != curVisible)
        {
            container.Children.Remove(card);


            container.Children.Insert(InsertIndexAfterVisibleSlot(dst, container), card);
        }

        RestoreDragFolds(animate: true, card);
        _pressArmedCard = null;





        if (ReferenceEquals(container, GroupsContainer))
        {
            var topLevel = GroupsContainer.Children.OfType<Border>()
                .Where(b => _entryIds.ContainsKey(b))
                .ToList();
            if (topLevel.Count > 0)
            {
                var seen = topLevel.ToHashSet();
                _standaloneEntries = topLevel.Concat(_standaloneEntries.Where(b => !seen.Contains(b))).ToList();
            }
        }

        PersistAll();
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




    private int InsertIndexAfterVisibleSlot(int visibleSlot, Panel container)
    {
        FrameworkElement? before = null, after = null;
        int seen = 0;
        foreach (var child in container.Children)
        {
            if (ReferenceEquals(child, _dropIndicator)) continue;
            if (child is not FrameworkElement fe || fe.Visibility != Visibility.Visible) continue;
            if (seen == visibleSlot - 1) before = fe;
            if (seen == visibleSlot) { after = fe; break; }
            seen++;
        }
        if (before != null) return container.Children.IndexOf(before) + 1;
        if (after != null) return container.Children.IndexOf(after);
        return container.Children.Count;
    }
}

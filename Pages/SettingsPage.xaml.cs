using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.UI;
using Windows.Security.Credentials.UI;
using Novara.Services;
using WinRT.Interop;
using Windows.ApplicationModel.DataTransfer;

namespace Novara.Pages;

public sealed partial class SettingsPage : Page
{

    private readonly System.Collections.Generic.Dictionary<Grid, int> _overlayAnimGens = new();
    private readonly System.Collections.Generic.Dictionary<Grid, Border> _overlayDialogs = new();





    private readonly DialogUi.DialogScrollFit _dialogScrollFit = new();
    private readonly DialogUi.DialogWidthFit _dialogWidthFit = new();

    private void ShowOverlay(Grid overlay, Border dialog, CompositeTransform transform)
        => DialogUi.ShowOverlay(SettingsRoot, _overlayAnimGens, _overlayDialogs, overlay, dialog, transform, _dialogWidthFit);


    private void InstallFocusTrap(Grid overlay, Border dialog)
        => DialogUi.InstallFocusTrap(SettingsRoot, overlay, dialog);











    private void RegisterDialogClamp(Grid overlay, Border dialog)
        => DialogUi.RegisterDialogClamp(SettingsRoot, _overlayAnimGens, _overlayDialogs, overlay, dialog, _dialogWidthFit);
    private void ReclampVisibleDialogs()
        => DialogUi.ReclampVisibleDialogs(SettingsRoot, _overlayDialogs, _dialogScrollFit, _dialogWidthFit);
    private void HideOverlay(Grid overlay, Border dialog, CompositeTransform transform, Action onCompleted)
        => DialogUi.HideOverlay(SettingsRoot, _overlayAnimGens, _overlayDialogs, overlay, dialog, transform, onCompleted);

    private string _currentTheme = App.CurrentTheme;
    private string _pendingTheme = string.Empty;
    private (bool Anim, bool Lift)? _pendingAnimationToggle;
    private string _autoStart = "关闭";
    private string _contextMenu = "开启";
    private string _closeBehavior = "直接退出";
    private string _currentLanguage = "";
    private string? _pendingLanguage;
    private bool _restarting;
    private bool _languageRestartAnimating;
    private bool _isPrivacyLockEnabled = false;
    private readonly HashSet<string> _visibleTabs = new() { "备忘", "文件", "计划", "日记" };

    private bool _themeRestartAnimating;



    private bool _themeRestartHiding;
    private bool _languageRestartHiding;


    private bool _animAutoLockSync;
    private bool _animQuickCaptureInfo;
    private bool _autoLockOnSystemLock;
    private int _autoLockSeconds;
    private bool _welcomeOnLaunch;



    private static readonly string[] TabNames = { "备忘", "文件", "计划", "日记" };

    private readonly Dictionary<Control, System.Threading.CancellationTokenSource> _flashCtsMap = new();
    private readonly Dictionary<Control, Microsoft.UI.Xaml.Media.Brush> _flashOriginalBgs = new();


    internal async void ScrollToMain()
    {
        await Services.SmoothScroller.ScrollToTopAsync(SettingsMainScroll);
    }

    private void Title_Tapped(object sender, TappedRoutedEventArgs e) => ScrollToMain();

    public SettingsPage()
    {
        InitializeComponent();
        App.ApplyAutomationNames(this);
        SettingsTitleText.Text = App.GetString("Setting_Title_Page");

        FooterBrandText.Text = "Version";
        FooterVersionText.Text = Novara.Services.UpdateService.CurrentVersion;
        UpdateCheckButtonText.Text = App.GetString("Setting_Update_Button");
        EdgeMenuTitleText.Text = App.GetString("Setting_EdgeMenu_Title");
        UpdateTitleText.Text = App.GetString("Setting_Update_Title");


        Novara.Services.DialogDepth.AttachContainer((Grid)Content, autoVeil: true);


        foreach (var dangerIcon in new Microsoft.UI.Xaml.Controls.PathIcon[]
        {
            PrivacyLockWarnDangerIcon, CloseLockDangerIcon,
        })
            dangerIcon.Data = App.CreateGeometry(IconData.Danger);
        KeyDown += Page_KeyDown;
        SettingsRoot.SizeChanged += (_, _) => ReclampVisibleDialogs();
        BackPathIcon.Data = (Geometry)Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue(typeof(Geometry), IconData.Back);

        Unloaded += (_, _) =>
        {
            DialogUi.CancelAllFlashes(_flashCtsMap);

            SetPasswordOverlay.Visibility = Visibility.Collapsed;
            ChangePasswordOverlay.Visibility = Visibility.Collapsed;
            ClosePrivacyLockOverlay.Visibility = Visibility.Collapsed;
            ThemeRestartOverlay.Visibility = Visibility.Collapsed;
            LanguageRestartOverlay.Visibility = Visibility.Collapsed;
            PrivacyLockWarningOverlay.Visibility = Visibility.Collapsed;
            AutoLockSyncConfirmOverlay.Visibility = Visibility.Collapsed;
            WindowsHelloOverlay.Visibility = Visibility.Collapsed;



            QuickCaptureInfoOverlay.Visibility = Visibility.Collapsed;


            UpdateDialogOverlay.Visibility = Visibility.Collapsed;
            UpdateUpToDateOverlay.Visibility = Visibility.Collapsed;

            _animSetPwd = _animChangePwd = _animCloseLock = _animWarn = false;
            _closeLockDialogGen++;
            _closeLockVerifyInFlight = false;
            _winHelloGen++;
            _winHelloCts?.Cancel();
            _winHelloCts?.Dispose();
            _winHelloCts = null;
            _winHelloFlowGen = 0;
            _themeRestartAnimating = _languageRestartAnimating = false;
            _themeRestartHiding = _languageRestartHiding = false;
            _animAutoLockSync = false;
            _animQuickCaptureInfo = false;
            _animWinHello = false;




            _animWarnShow = false;


            SetPasswordBox.Password = "";
            SetPasswordConfirmBox.Password = "";
            ChangePasswordOldBox.Password = "";
            ChangePasswordNewBox.Password = "";
            ChangePasswordConfirmBox.Password = "";
            ClosePrivacyLockPasswordBox.Password = "";
        };
        Loaded += (_, _) =>
        {
            AnimationTitleText.Text = App.GetString("Setting_Animation_Title");
            ToolTipService.SetToolTip(PathPropertyRefreshButton, App.GetString("Setting_PathProps_Refresh"));
            ToolTipService.SetToolTip(MemoDisplayButton, App.GetString("Setting_MemoDisplay_Desc"));
            UpdatePathPropertyRefreshLabel();
            UpdateMemoDisplayLabel();

            if (App.IsAnimationsEnabled) CardsFloatIn.Begin();
            else App.ShowCardsStatically(Card5, AutoLockCard, QuickCaptureCard, Card2, MemoDisplayCard, PathPropertyCard, ContextMenuCard, Card1, Card3, CardAnimation, Card8, Card6, EdgeMenuCard, WelcomeCard, UpdateCard, Card9);

            var settings = App.Store?.Database.AppSettings;
            if (settings != null)
            {
                _currentTheme = string.IsNullOrEmpty(settings.Theme) ? "跟随系统" : settings.Theme;
                UpdateAnimationButton();

                try { _autoStart = StartupService.IsEnabled() ? "开启" : "关闭"; }
                catch { _autoStart = settings.AutoStart ? "开启" : "关闭"; }
                _contextMenu = ContextMenuService.IsRegistered() ? "开启" : "关闭";
                _closeBehavior = string.IsNullOrEmpty(settings.CloseBehavior) ? "直接退出" : settings.CloseBehavior;
                _pathPropertyMinutes = settings.PathPropertyRefreshMinutes;
                UpdatePathPropertyRefreshLabel();
                _memoDisplayMode = MemoDisplayMode.Normalize(settings.MemoCardDisplayMode);
                UpdateMemoDisplayLabel();
                if (settings.VisibleTabs is { Count: > 0 } tabs)
                {
                    _visibleTabs.Clear();
                    foreach (var t in tabs) _visibleTabs.Add(t);
                }
                _isPrivacyLockEnabled = settings.PrivacyLockEnabled;
                _currentLanguage = settings.AppLanguage ?? "";
                _welcomeOnLaunch = settings.WelcomeOnLaunch;
                _edgeMenuSide = string.IsNullOrWhiteSpace(settings.EdgeMenuSide) ? "左侧" : settings.EdgeMenuSide;
            }
            else
            {
                _autoStart = StartupService.IsEnabled() ? "开启" : "关闭";
                _contextMenu = ContextMenuService.IsRegistered() ? "开启" : "关闭";
            }
            UpdateThemeButton();
            UpdatePrivacyLockUI();
            UpdateAutoStartButton();
            UpdateContextMenuButton();
            UpdateCloseBehaviorButton();
            UpdateLanguageButton();
            UpdateWelcomeButton();
            UpdateEdgeMenuButton();
            UpdateTabsButton();
            RefreshUpdateDot();
            ConsumeQueuedUpdate();
            App.MainWindow?.ApplyVisibleTabs(_visibleTabs);
        };
    }


    private void FlashTextBox(Control tb) => DialogUi.FlashTextBox(_flashCtsMap, _flashOriginalBgs, tb);



    private static void ShowPasswordError(PasswordBox box, TextBlock error, string message)
    {


        PasswordFeedback.ShowError(box);
        error.Text = message;
        error.Visibility = Visibility.Visible;
        box.Focus(FocusState.Programmatic);
    }

    private static void ClearPasswordError(PasswordBox box, TextBlock error)
    {

        PasswordFeedback.ClearError(box);
        error.Visibility = Visibility.Collapsed;
    }

    private void ChangePasswordOldBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        ClearPasswordError(ChangePasswordOldBox, ChangePasswordOldError);
        UpdateChangePasswordConfirmEnabled();
    }

    private void ClosePrivacyLockPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        => ClearPasswordError(ClosePrivacyLockPasswordBox, ClosePrivacyLockPasswordError);

    private void ApplyToggleState(Button btn, bool on)
    {


        btn.Style = on ? (Style)Application.Current.Resources["NovaraPrimaryButtonStyle"]
                       : (Style)Application.Current.Resources["NovaraSurfaceButtonStyle"];
        btn.Background = on ? App.GetBrush("AppPrimaryButtonBrush")
                            : App.GetBrush("AppSurfaceBrush");
        btn.Foreground = on ? new SolidColorBrush(Color.FromArgb(255, 255, 255, 255))
                            : App.GetBrush("AppTextSecondaryBrush");
    }

    private static void PersistSetting(Action<Novara.Models.AppSettings> mutate)
    {
        var store = App.Store;
        if (store == null) return;
        mutate(store.Database.AppSettings);
        store.SaveAsync();
    }

    public void StealFocus() => FocusSink.Focus(FocusState.Programmatic);

    private void Page_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Escape) return;
        if (PrivacyLockWarningOverlay.Visibility == Visibility.Visible) { HidePrivacyLockWarningDialog(); e.Handled = true; return; }
        if (LanguageRestartOverlay.Visibility == Visibility.Visible) { _pendingLanguage = null; HideLanguageRestartOverlay(); e.Handled = true; return; }
        if (ThemeRestartOverlay.Visibility == Visibility.Visible) { _pendingTheme = string.Empty; _pendingAnimationToggle = null; HideThemeRestartOverlay(); e.Handled = true; return; }
        if (ChangePasswordOverlay.Visibility == Visibility.Visible) { if (_changePwdInFlight) { e.Handled = true; return; } HideChangePasswordDialog(); e.Handled = true; return; }
        if (ClosePrivacyLockOverlay.Visibility == Visibility.Visible) { HideClosePrivacyLockDialog(); e.Handled = true; return; }
        if (SetPasswordOverlay.Visibility == Visibility.Visible) { if (_setPwdInFlight) { e.Handled = true; return; } HideSetPasswordDialog(); e.Handled = true; return; }

        if (WindowsHelloOverlay.Visibility == Visibility.Visible) { HideWindowsHelloDialog(); e.Handled = true; return; }

        if (QuickCaptureInfoOverlay.Visibility == Visibility.Visible) { HideQuickCaptureInfoDialog(); e.Handled = true; return; }
        if (AutoLockSyncConfirmOverlay.Visibility == Visibility.Visible) { HideAutoLockSyncConfirmDialog(); e.Handled = true; return; }
        if (UpdateUpToDateOverlay.Visibility == Visibility.Visible) { HideUpdateUpToDateDialog(); e.Handled = true; return; }
        if (UpdateDialogOverlay.Visibility == Visibility.Visible) { CancelUpdateInteraction(); e.Handled = true; return; }
    }

    private void BackButton_Click(object sender, RoutedEventArgs e)
    {
        App.MainWindow?.NavigateBackFromSettings();
    }

    private static string TabNameLabel(string name) => name switch
    {
        "备忘" => App.GetString("Nav_Tab_Memo"),
        "文件" => App.GetString("Nav_Tab_File"),
        "计划" => App.GetString("Nav_Tab_Plan"),
        "日记" => App.GetString("Nav_Tab_Diary"),
        _ => name
    };

    private void ThemeButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout { MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"] };
        var accentBrush = App.GetBrush("AppTextPrimaryBrush");
        var normalBrush = App.GetBrush("AppTextSecondaryBrush");

        MenuFlyoutItem MakeItem(string text, bool active)
        {
            var item = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = text, Foreground = active ? accentBrush : normalBrush };
            if (active) item.Icon = new FontIcon { Glyph = "", FontSize = 12, Foreground = accentBrush };
            return item;
        }

        var darkItem = MakeItem(App.GetString("Setting_Theme_Dark"), _currentTheme == "深色模式");
        var lightItem = MakeItem(App.GetString("Setting_Theme_Light"), _currentTheme == "浅色模式");
        var systemItem = MakeItem(App.GetString("Setting_Theme_System"), _currentTheme == "跟随系统");

        var paperItems = new List<MenuFlyoutItem>();
        for (var i = 0; i < PaperTheme.Names.Length; i++)
        {
            var name = PaperTheme.Names[i];
            var item = MakeItem(App.GetString(PaperTheme.LabelKeys[i]), _currentTheme == name);
            item.Click += (_, _) => HandleThemeSelection(name);
            paperItems.Add(item);
        }

        darkItem.Click += (_, _) => HandleThemeSelection("深色模式");
        lightItem.Click += (_, _) => HandleThemeSelection("浅色模式");
        systemItem.Click += (_, _) => HandleThemeSelection("跟随系统");

        menu.Items.Add(darkItem); menu.Items.Add(lightItem); menu.Items.Add(systemItem);
        foreach (var pi in paperItems) menu.Items.Add(pi);
        menu.ShowAt(ThemeButton, new Windows.Foundation.Point(0, ThemeButton.ActualHeight + 4));
    }







    private void AnimationButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout { MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"] };
        var accentBrush = App.GetBrush("AppTextPrimaryBrush");
        var normalBrush = App.GetBrush("AppTextSecondaryBrush");

        bool animOn = App.IsAnimationsEnabled;
        bool liftOnlyOff = animOn && !App.IsHoverLiftEnabled;

        MenuFlyoutItem MakeItem(string text, bool active)
        {
            var item = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = text, Foreground = active ? accentBrush : normalBrush };
            if (active) item.Icon = new FontIcon { Glyph = "\uE73E", FontSize = 12, Foreground = accentBrush };
            return item;
        }
        var onItem = MakeItem(App.GetString("Setting_Autostart_On"), animOn && !liftOnlyOff);
        var noLiftItem = MakeItem(App.GetString("Setting_Anim_NoLift"), liftOnlyOff);
        var offItem = MakeItem(App.GetString("Setting_Autostart_Off"), !animOn);
        onItem.Click += (_, _) => RequestAnimationsEnabled(true, hoverLift: true);
        noLiftItem.Click += (_, _) => RequestAnimationsEnabled(true, hoverLift: false);
        offItem.Click += (_, _) => RequestAnimationsEnabled(false, hoverLift: null);
        menu.Items.Add(onItem); menu.Items.Add(noLiftItem); menu.Items.Add(offItem);
        menu.ShowAt(AnimationButton, new Windows.Foundation.Point(0, AnimationButton.ActualHeight + 4));
    }





    private void RequestAnimationsEnabled(bool enabled, bool? hoverLift)
    {
        if (App.IsAnimationsEnabled == enabled)
        {

            if (hoverLift is bool lift && App.IsHoverLiftEnabled != lift)
            {
                if (App.Store is { } liftStore)
                {
                    liftStore.Database.AppSettings.HoverLiftEnabled = lift;
                    if (!liftStore.SaveSync())
                    {
                        liftStore.Database.AppSettings.HoverLiftEnabled = !lift;
                    }
                }
                UpdateAnimationButton();
            }
            return;
        }
        if (_themeRestartAnimating) return;
        _pendingTheme = string.Empty;
        _pendingAnimationToggle = (enabled, hoverLift ?? App.IsHoverLiftEnabled);
        ShowThemeRestartOverlay();
    }

    private void UpdateAnimationButton()
    {

        AnimationButtonText.Text = App.GetString(
            !App.IsAnimationsEnabled ? "Setting_Autostart_Off"
            : App.IsHoverLiftEnabled ? "Setting_Autostart_On"
            : "Setting_Anim_NoLift");
        ApplyToggleState(AnimationButton, App.IsAnimationsEnabled);
    }

    private void HandleThemeSelection(string theme)
    {
        if (theme == _currentTheme) return;
        if (_themeRestartAnimating) return;
        _pendingAnimationToggle = null;
        _pendingTheme = theme;
        ShowThemeRestartOverlay();
    }






private void ShowThemeRestartOverlay()
    {
        _themeRestartHiding = false;
        if (_themeRestartAnimating) return;
        _themeRestartAnimating = true;


        bool isAnimation = _pendingAnimationToggle is not null;
        ThemeRestartTitleText.Text = App.GetString(isAnimation ? "Setting_AnimationRestart_Title" : "Setting_ThemeRestart_Title");
        ThemeRestartBodyText.Text = App.GetString(isAnimation ? "Setting_AnimationRestart_Tip" : "Theme_Restart_ConfirmTip");
        ThemeRestartScrim.Opacity = 0;


        ThemeRestartDialog.Opacity = 0;


        ThemeRestartDialogTransform.ScaleX = 0.94; ThemeRestartDialogTransform.ScaleY = 0.94; ThemeRestartDialogTransform.TranslateY = 24;
        RegisterDialogClamp(ThemeRestartOverlay, ThemeRestartDialog);
        ThemeRestartOverlay.Visibility = Visibility.Visible;
        InstallFocusTrap(ThemeRestartOverlay, ThemeRestartDialog);
        var sb = new Storyboard();
        var sa = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(250) };
        Storyboard.SetTarget(sa, ThemeRestartScrim); Storyboard.SetTargetProperty(sa, "Opacity");
        sb.Children.Add(sa);
        var da = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(300) };
        Storyboard.SetTarget(da, ThemeRestartDialog); Storyboard.SetTargetProperty(da, "Opacity");
        sb.Children.Add(da);
        Motion.AddDialogShowTransform(sb, ThemeRestartDialogTransform);
        sb.Completed += (_, _) => _themeRestartAnimating = false;
        sb.Begin();
    }

    private void HideThemeRestartOverlay()
    {





        if (_themeRestartHiding) return;
        _themeRestartHiding = true;
        var sb = new Storyboard();
        var sa = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(sa, ThemeRestartScrim); Storyboard.SetTargetProperty(sa, "Opacity");
        sb.Children.Add(sa);
        var da = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(da, ThemeRestartDialog); Storyboard.SetTargetProperty(da, "Opacity");
        sb.Children.Add(da);
        Motion.AddDialogHideTransform(sb, ThemeRestartDialogTransform);
        sb.Completed += (_, _) => { ThemeRestartOverlay.Visibility = Visibility.Collapsed; _themeRestartHiding = false; };
        sb.Begin();
    }

    private async void ThemeRestartConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (_restarting) return;
        _restarting = true;



        if (await MainWindow.FlushPendingEditorForRestartAsync()) { _restarting = false; return; }


        if (ThemeRestartOverlay.Visibility != Visibility.Visible) { _restarting = false; return; }
        if (_pendingAnimationToggle is null && string.IsNullOrEmpty(_pendingTheme)) { _restarting = false; return; }



        if (_pendingAnimationToggle is { } animPending)
        {
            _pendingAnimationToggle = null;
            HideThemeRestartOverlay();
            if (App.Store is { } animStore)
            {
                var prevAnim = animStore.Database.AppSettings.AnimationsEnabled;
                var prevLift = animStore.Database.AppSettings.HoverLiftEnabled;
                animStore.Database.AppSettings.AnimationsEnabled = animPending.Anim;
                animStore.Database.AppSettings.HoverLiftEnabled = animPending.Lift;
                if (!animStore.SaveSync())
                {
                    _restarting = false;
                    animStore.Database.AppSettings.AnimationsEnabled = prevAnim;
                    animStore.Database.AppSettings.HoverLiftEnabled = prevLift;
                    UpdateAnimationButton();
                    return;
                }
            }
            UpdateAnimationButton();
            RestartAppNow();
            return;
        }

        var oldTheme = _currentTheme;
        _currentTheme = _pendingTheme;
        UpdateThemeButton();
        _pendingTheme = string.Empty;
        HideThemeRestartOverlay();

        if (App.Store is { } ts)
        {
            ts.Database.AppSettings.Theme = _currentTheme;
            if (!ts.SaveSync())
            {
                _restarting = false;
                _currentTheme = oldTheme;
                ts.Database.AppSettings.Theme = oldTheme;
                UpdateThemeButton();
                return;
            }
        }

        string stickyTheme = _currentTheme == "深色模式" ? "dark" : _currentTheme == "浅色模式" || PaperTheme.IsPaperName(_currentTheme) ? "light" : Services.StickySync.ResolveTheme();
        Services.StickySync.UpdateTheme(stickyTheme);
        PaperTheme.WriteHint(_currentTheme);

        RestartAppNow();
    }





    private void RestartAppNow()
    {
        var outcome = MainWindow.RestartNow();
        if (outcome == MainWindow.RestartOutcome.Ok) return;
        _restarting = false;

        if (outcome == MainWindow.RestartOutcome.EditorDirty)
            App.ShowToast(App.GetString("Common_Restart_EditorDirty"), ToastTone.Error);
        else if (outcome == MainWindow.RestartOutcome.SaveFailed)
            App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
        else if (outcome == MainWindow.RestartOutcome.LaunchFailed)
        {

            App.ShowToast(App.GetString("Common_Restart_LaunchFailed"), ToastTone.Error);
            Services.CrashLogger.LogNote("SettingsPage.RestartAppNow", "新进程启动失败，保持当前会话（可重试）");
        }
    }

    private void ThemeRestartCancel_Click(object sender, RoutedEventArgs e)
    {
        _pendingTheme = string.Empty;
        _pendingAnimationToggle = null;
        HideThemeRestartOverlay();
    }

    private void ThemeRestartClose_Click(object sender, RoutedEventArgs e)
    {
        _pendingTheme = string.Empty;
        _pendingAnimationToggle = null;
        HideThemeRestartOverlay();
    }

    private void ThemeRestartScrim_Tapped(object sender, TappedRoutedEventArgs e)
    {
        _pendingTheme = string.Empty;
        _pendingAnimationToggle = null;
        HideThemeRestartOverlay();
    }

    private void CustomizeTabsButton_Click(object sender, RoutedEventArgs e)
    {
        ShowTabsMenu();
    }


    private void UpdateTabsButton()
        => ApplyToggleState(CustomizeTabsButton, _visibleTabs.Count < TabNames.Length);

    private void ShowTabsMenu()
    {
        var menu = new MenuFlyout { MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"] };
        var accentBrush = App.GetBrush("AppTextPrimaryBrush");
        var normalBrush = App.GetBrush("AppTextSecondaryBrush");

        foreach (var name in TabNames)
        {
            bool active = _visibleTabs.Contains(name);
            var item = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = TabNameLabel(name), Foreground = active ? accentBrush : normalBrush };
            if (active) item.Icon = new FontIcon { Glyph = "\uE73E", FontSize = 12, Foreground = accentBrush };
            item.Click += (_, _) =>
            {
                if (_visibleTabs.Contains(name))
                {
                    if (_visibleTabs.Count > 1) _visibleTabs.Remove(name);
                }
                else _visibleTabs.Add(name);
                App.MainWindow?.ApplyVisibleTabs(_visibleTabs);
                PersistSetting(s => { s.VisibleTabs = _visibleTabs.ToList(); });
                UpdateTabsButton();
                DispatcherQueue.TryEnqueue(() => ShowTabsMenu());
            };
            menu.Items.Add(item);
        }

        menu.ShowAt(CustomizeTabsButton, new Windows.Foundation.Point(0, CustomizeTabsButton.ActualHeight + 4));
    }

    private void AutoStartButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout { MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"] };
        var accentBrush = App.GetBrush("AppTextPrimaryBrush");
        var normalBrush = App.GetBrush("AppTextSecondaryBrush");

        MenuFlyoutItem MakeItem(string text, bool active)
        {
            var item = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = text, Foreground = active ? accentBrush : normalBrush };
            if (active) item.Icon = new FontIcon { Glyph = "\uE73E", FontSize = 12, Foreground = accentBrush };
            return item;
        }




        var onItem = MakeItem(App.GetString("Setting_Autostart_On"), _autoStart == "开启");
        var offItem = MakeItem(App.GetString("Setting_Autostart_Off"), _autoStart == "关闭");

        onItem.Click += (_, _) =>
        {
            if (StartupService.Enable())
            {
                _autoStart = "开启";
                UpdateAutoStartButton();
                PersistSetting(s => s.AutoStart = true);
                App.ShowToast(App.GetString("Common_Toast_Switched"));
            }
            else
            {
                App.ShowToast(App.GetString("Setting_Autostart_FailOn"), ToastTone.Error);
            }
        };
        offItem.Click += (_, _) =>
        {
            if (StartupService.Disable())
            {
                _autoStart = "关闭";
                UpdateAutoStartButton();
                PersistSetting(s => s.AutoStart = false);
                App.ShowToast(App.GetString("Common_Toast_Switched"));
            }
            else
            {
                App.ShowToast(App.GetString("Setting_Autostart_FailOff"), ToastTone.Error);
            }
        };

        menu.Items.Add(onItem); menu.Items.Add(offItem);
        menu.ShowAt(AutoStartButton, new Windows.Foundation.Point(0, AutoStartButton.ActualHeight + 4));
    }

    private void UpdateAutoStartButton()
    {
        bool on = _autoStart == "开启";
        ((TextBlock)AutoStartButton.Content).Text = on ? App.GetString("Setting_Autostart_On") : App.GetString("Setting_Autostart_Off");
        ApplyToggleState(AutoStartButton, on);
    }

    private void ContextMenuButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout { MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"] };
        var accentBrush = App.GetBrush("AppTextPrimaryBrush");
        var normalBrush = App.GetBrush("AppTextSecondaryBrush");

        MenuFlyoutItem MakeItem(string text, bool active)
        {
            var item = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = text, Foreground = active ? accentBrush : normalBrush };
            if (active) item.Icon = new FontIcon { Glyph = "\uE73E", FontSize = 12, Foreground = accentBrush };
            return item;
        }


        var onItem = MakeItem(App.GetString("Setting_ContextMenu_On"), _contextMenu == "开启");
        var offItem = MakeItem(App.GetString("Setting_ContextMenu_Off"), _contextMenu == "关闭");

        onItem.Click += (_, _) =>
        {
            if (ContextMenuService.RegisterAll())
            {
                _contextMenu = "开启";
                UpdateContextMenuButton();
                PersistSetting(s => s.ContextMenu = true);
                App.ShowToast(App.GetString("Common_Toast_Switched"));
            }
            else
            {
                App.ShowToast(App.GetString("Setting_ContextMenu_FailOn"), ToastTone.Error);
            }
        };
        offItem.Click += (_, _) =>
        {
            if (ContextMenuService.UnregisterAll())
            {
                _contextMenu = "关闭";
                UpdateContextMenuButton();
                PersistSetting(s => s.ContextMenu = false);
                App.ShowToast(App.GetString("Common_Toast_Switched"));
            }
            else
            {
                App.ShowToast(App.GetString("Setting_ContextMenu_FailOff"), ToastTone.Error);
            }
        };

        menu.Items.Add(onItem); menu.Items.Add(offItem);
        menu.ShowAt(ContextMenuButton, new Windows.Foundation.Point(0, ContextMenuButton.ActualHeight + 4));
    }

    private void UpdateContextMenuButton()
    {
        bool on = _contextMenu == "开启";
        ((TextBlock)ContextMenuButton.Content).Text = on ? App.GetString("Setting_ContextMenu_On") : App.GetString("Setting_ContextMenu_Off");
        ApplyToggleState(ContextMenuButton, on);
    }












    private string _memoDisplayMode = MemoDisplayMode.Auto;

    private void MemoDisplayButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout { MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"] };
        var accentBrush = App.GetBrush("AppTextPrimaryBrush");
        var normalBrush = App.GetBrush("AppTextSecondaryBrush");

        MenuFlyoutItem MakeItem(string mode)
        {
            var item = new MenuFlyoutItem
            {
                Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
                Text = MemoDisplayLabel(mode),
                Foreground = mode == _memoDisplayMode ? accentBrush : normalBrush
            };
            if (mode == _memoDisplayMode) item.Icon = new FontIcon { Glyph = "\uE73E", FontSize = 12, Foreground = accentBrush };
            item.Click += (_, _) =>
            {
                if (mode == _memoDisplayMode) return;
                string old = _memoDisplayMode;
                _memoDisplayMode = mode;
                UpdateMemoDisplayLabel();
                if (App.Store is { } store)
                {
                    store.Database.AppSettings.MemoCardDisplayMode = mode;
                    if (!store.SaveSync())
                    {
                        _memoDisplayMode = old;
                        UpdateMemoDisplayLabel();
                        return;
                    }
                }
                App.MainWindow?.ApplyMemoDisplayModeSetting();
                App.ShowToast(App.GetString("Common_Toast_Switched"));
            };
            return item;
        }

        menu.Items.Add(MakeItem(MemoDisplayMode.Auto));
        menu.Items.Add(MakeItem(MemoDisplayMode.Fixed));
        menu.Items.Add(MakeItem(MemoDisplayMode.Memory));
        menu.ShowAt(MemoDisplayButton, new Windows.Foundation.Point(0, MemoDisplayButton.ActualHeight + 4));
    }

    private static string MemoDisplayLabel(string mode) => App.GetString(
        MemoDisplayMode.Normalize(mode) switch
        {
            var m when m == MemoDisplayMode.Fixed => "Setting_MemoDisplay_Fixed",
            var m when m == MemoDisplayMode.Memory => "Setting_MemoDisplay_Memory",
            _ => "Setting_MemoDisplay_Auto",
        });

    private void UpdateMemoDisplayLabel() => MemoDisplayText.Text = MemoDisplayLabel(_memoDisplayMode);

    private int _pathPropertyMinutes = 0;

    private void PathPropertyRefreshButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout { MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"] };
        var accentBrush = App.GetBrush("AppTextPrimaryBrush");
        var normalBrush = App.GetBrush("AppTextSecondaryBrush");

        MenuFlyoutItem MakeItem(int minutes)
        {
            var item = new MenuFlyoutItem
            {
                Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
                Text = PathPropertyRefreshLabel(minutes),
                Foreground = minutes == _pathPropertyMinutes ? accentBrush : normalBrush
            };
            if (minutes == _pathPropertyMinutes) item.Icon = new FontIcon { Glyph = "\uE73E", FontSize = 12, Foreground = accentBrush };
            item.Click += (_, _) =>
            {
                if (minutes == _pathPropertyMinutes) return;
                int old = _pathPropertyMinutes;
                _pathPropertyMinutes = minutes;
                UpdatePathPropertyRefreshLabel();
                if (App.Store is { } store)
                {
                    store.Database.AppSettings.PathPropertyRefreshMinutes = minutes;
                    if (!store.SaveSync())
                    {
                        _pathPropertyMinutes = old;
                        UpdatePathPropertyRefreshLabel();
                        return;
                    }
                }
                Services.PathPropertyService.SyncRefreshTimer();
                Services.PathPropertyService.NotifyFeatureToggled();
                App.ShowToast(App.GetString("Common_Toast_Switched"));
            };
            return item;
        }

        foreach (var m in new[] { 0, 15, 30, 60, 180, -1 }) menu.Items.Add(MakeItem(m));
        menu.ShowAt(PathPropertyRefreshButton, new Windows.Foundation.Point(0, PathPropertyRefreshButton.ActualHeight + 4));
    }



    private static string PathPropertyRefreshLabel(int minutes) => minutes switch
    {
        15 => App.GetString("Setting_PathProps_15m"),
        30 => App.GetString("Setting_PathProps_30m"),
        60 => App.GetString("Setting_PathProps_1h"),
        180 => App.GetString("Setting_PathProps_3h"),
        -1 => App.GetString("Setting_PathProps_Off"),
        _ => App.GetString("Setting_PathProps_Default"),
    };

    private void UpdatePathPropertyRefreshLabel()
    {
        PathPropertyRefreshText.Text = PathPropertyRefreshLabel(_pathPropertyMinutes);
    }






private void ShowSetPasswordDialog()
    {
        _animSetPwd = false;

        SetPasswordBox.Password = "";
        SetPasswordConfirmBox.Password = "";
        UpdateSetPasswordConfirmEnabled();
        SetPasswordLockoutCheckBox.IsChecked = PasswordService.IsLockoutEnabled();
        SetPasswordDialogTransform.ScaleX = 0.94; SetPasswordDialogTransform.ScaleY = 0.94; SetPasswordDialogTransform.TranslateY = 24;
        SetPasswordDialog.Opacity = 0;
        SetPasswordScrim.Opacity = 0;
        RegisterDialogClamp(SetPasswordOverlay, SetPasswordDialog);
        SetPasswordOverlay.Visibility = Visibility.Visible;
        InstallFocusTrap(SetPasswordOverlay, SetPasswordDialog);
        var sb = new Storyboard();
        var si = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(250) };
        Storyboard.SetTarget(si, SetPasswordScrim); Storyboard.SetTargetProperty(si, "Opacity"); sb.Children.Add(si);
        var di = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(300) };
        Storyboard.SetTarget(di, SetPasswordDialog); Storyboard.SetTargetProperty(di, "Opacity"); sb.Children.Add(di);
        Motion.AddDialogShowTransform(sb, SetPasswordDialogTransform);
        sb.Begin();
    }

    private void PrivacyLockButton_Click(object sender, RoutedEventArgs e)
    {
        ShowSetPasswordDialog();
    }

    private void HideSetPasswordDialog()
    {
        if (_animSetPwd) return;
        _animSetPwd = true;
        var sb = new Storyboard();
        var so = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(so, SetPasswordScrim); Storyboard.SetTargetProperty(so, "Opacity"); sb.Children.Add(so);
        var d = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(d, SetPasswordDialog); Storyboard.SetTargetProperty(d, "Opacity"); sb.Children.Add(d);
        Motion.AddDialogHideTransform(sb, SetPasswordDialogTransform);
        sb.Completed += (_, _) =>
        {
            SetPasswordOverlay.Visibility = Visibility.Collapsed;


            SetPasswordBox.Password = "";
            SetPasswordConfirmBox.Password = "";
            _animSetPwd = false;
        };
        sb.Begin();
    }



    private void SetPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        UpdateLockPasswordStrength(SetPasswordBox, SetPasswordStrengthText);
        UpdateSetPasswordConfirmEnabled();
    }

    private void ChangePasswordNewBox_PasswordChanged(object sender, RoutedEventArgs e)
    {
        UpdateLockPasswordStrength(ChangePasswordNewBox, ChangePasswordStrengthText);
        UpdateChangePasswordConfirmEnabled();
    }


    private void SetPasswordConfirmBox_PasswordChanged(object sender, RoutedEventArgs e)
        => UpdateSetPasswordConfirmEnabled();

    private void ChangePasswordConfirmBox_PasswordChanged(object sender, RoutedEventArgs e)
        => UpdateChangePasswordConfirmEnabled();



    private void UpdateSetPasswordConfirmEnabled()
    {
        if (_setPwdInFlight) return;
        var pw = SetPasswordBox.Password;
        var confirm = SetPasswordConfirmBox.Password;
        SetPasswordConfirmButton.IsEnabled = pw.Length >= 6 && pw == confirm;
    }



    private void UpdateChangePasswordConfirmEnabled()
    {
        if (_changePwdInFlight) return;
        var oldPw = ChangePasswordOldBox.Password;
        var newPw = ChangePasswordNewBox.Password;
        var confirmPw = ChangePasswordConfirmBox.Password;
        ChangePasswordConfirmButton.IsEnabled = oldPw.Length > 0 && newPw.Length >= 6 && newPw == confirmPw;
    }

    private static void UpdateLockPasswordStrength(PasswordBox box, TextBlock text)
    {
        var pw = box.Password;
        if (pw.Length == 0) { text.Visibility = Visibility.Collapsed; return; }
        text.Visibility = Visibility.Visible;
        switch (Novara.Services.PasswordStrength.RateLockPassword(pw))
        {
            case Novara.Services.BackupPasswordStrength.Strong:
                text.Text = App.GetString("Setting_EncBackup_StrengthStrong");
                text.Foreground = App.GetBrush("AppPasswordStrengthStrongBrush");
                break;
            case Novara.Services.BackupPasswordStrength.Medium:
                text.Text = App.GetString("Setting_EncBackup_StrengthMedium");
                text.Foreground = App.GetBrush("AppPasswordStrengthMediumBrush");
                break;
            default:
                text.Text = App.GetString("Setting_EncBackup_StrengthWeak");
                text.Foreground = App.GetBrush("AppDangerTextBrush");
                break;
        }
    }

    private void SetPasswordClose_Click(object sender, RoutedEventArgs e)
    {
        if (_setPwdInFlight) return;
        HideSetPasswordDialog();
    }

    private void SetPasswordScrim_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (_setPwdInFlight) return;
        if (ReferenceEquals(e.OriginalSource, SetPasswordScrim)) HideSetPasswordDialog();
    }

    private void ChangePasswordButton_Click(object sender, RoutedEventArgs e)
    {
        _animChangePwd = false;
        ChangePasswordOldBox.Password = "";
        ChangePasswordNewBox.Password = "";
        ChangePasswordConfirmBox.Password = "";
        ClearPasswordError(ChangePasswordOldBox, ChangePasswordOldError);
        UpdateChangePasswordConfirmEnabled();
        ChangePasswordDialogTransform.ScaleX = 0.94; ChangePasswordDialogTransform.ScaleY = 0.94; ChangePasswordDialogTransform.TranslateY = 24;
        ChangePasswordDialog.Opacity = 0;
        ChangePasswordScrim.Opacity = 0;
        RegisterDialogClamp(ChangePasswordOverlay, ChangePasswordDialog);
        ChangePasswordOverlay.Visibility = Visibility.Visible;
        InstallFocusTrap(ChangePasswordOverlay, ChangePasswordDialog);
        var sb = new Storyboard();
        var si = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(250) };
        Storyboard.SetTarget(si, ChangePasswordScrim); Storyboard.SetTargetProperty(si, "Opacity"); sb.Children.Add(si);
        var di = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(300) };
        Storyboard.SetTarget(di, ChangePasswordDialog); Storyboard.SetTargetProperty(di, "Opacity"); sb.Children.Add(di);
        Motion.AddDialogShowTransform(sb, ChangePasswordDialogTransform);
        sb.Begin();
    }

    private void HideChangePasswordDialog()
    {
        if (_animChangePwd) return;
        _animChangePwd = true;
        var sb = new Storyboard();
        var so = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(so, ChangePasswordScrim); Storyboard.SetTargetProperty(so, "Opacity"); sb.Children.Add(so);
        var d = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(d, ChangePasswordDialog); Storyboard.SetTargetProperty(d, "Opacity"); sb.Children.Add(d);
        Motion.AddDialogHideTransform(sb, ChangePasswordDialogTransform);
        sb.Completed += (_, _) =>
        {
            ChangePasswordOverlay.Visibility = Visibility.Collapsed;


            ChangePasswordOldBox.Password = "";
            ChangePasswordNewBox.Password = "";
            ChangePasswordConfirmBox.Password = "";
            ClearPasswordError(ChangePasswordOldBox, ChangePasswordOldError);
            _animChangePwd = false;
        };
        sb.Begin();
    }

    private void ChangePasswordClose_Click(object sender, RoutedEventArgs e)
    {
        if (_changePwdInFlight) return;
        HideChangePasswordDialog();
    }

    private void ChangePasswordScrim_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (_changePwdInFlight) return;
        if (ReferenceEquals(e.OriginalSource, ChangePasswordScrim)) HideChangePasswordDialog();
    }

    private async void ChangePasswordConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (_animChangePwd) return;
        if (_changePwdInFlight) return;
        var oldPw = ChangePasswordOldBox.Password;
        var newPw = ChangePasswordNewBox.Password;
        var confirmPw = ChangePasswordConfirmBox.Password;



        if (newPw.Length < 6)
        {
            FlashTextBox(ChangePasswordNewBox);
            return;
        }
        if (confirmPw.Length < 6)
        {
            FlashTextBox(ChangePasswordConfirmBox);
            return;
        }
        if (newPw != confirmPw)
        {
            FlashTextBox(ChangePasswordConfirmBox);
            return;
        }



        _changePwdInFlight = true;
        ChangePasswordConfirmButton.IsEnabled = false;
        ChangePasswordCancelButton.IsEnabled = false;
        ChangePasswordOldBox.IsEnabled = false;
        ChangePasswordNewBox.IsEnabled = false;
        ChangePasswordConfirmBox.IsEnabled = false;
        var oldAtStart = oldPw;
        var newAtStart = newPw;
        var confirmAtStart = confirmPw;
        int changeStage = 3;
        try
        {

            bool sameAsSpace;
            try { sameAsSpace = await System.Threading.Tasks.Task.Run(() => SealService.Current.MatchesSpacePassword(newPw)); }
            catch { sameAsSpace = false; }
            if (sameAsSpace)
            {
                App.ShowToast(App.GetString("Seal_MainPwd_SameAsSpace"), ToastTone.Error);
                FlashTextBox(ChangePasswordNewBox);
                return;
            }

            if (ChangePasswordOldBox.Password != oldAtStart || ChangePasswordNewBox.Password != newAtStart || ChangePasswordConfirmBox.Password != confirmAtStart)
            {
                App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
                return;
            }

            changeStage = await System.Threading.Tasks.Task.Run(() =>
            {


                if (PasswordService.IsLockoutActive(out _)) return 6;
                if (!PasswordService.Verify(oldPw))
                {


                    switch (PasswordService.CheckSecurityHealth())
                    {
                        case PasswordService.SecurityHealth.Ok:
                            PasswordService.RegisterFailedAttempt();
                            return PasswordService.IsLockoutActive(out _) ? 6 : 1;
                        case PasswordService.SecurityHealth.TransientError:
                            return 7;
                        default:
                            return 8;
                    }
                }
                PasswordService.RegisterSuccessfulAttempt();
                if (!PasswordService.StageChange(newPw)) return 2;
                if (App.Store?.Reencrypt(newPw) == false) { PasswordService.DiscardStaged(); return 3; }
                if (PasswordService.PromoteStaged()) return 0;

                if (App.Store?.Reencrypt(oldPw) != true) return 5;
                PasswordService.DiscardStaged();
                return 4;
            });
        }
        catch (Exception ex)
        {

            Services.CrashLogger.LogNote("ChangePassword", ex.Message);
            changeStage = 3;
        }
        finally
        {
            _changePwdInFlight = false;
            ChangePasswordCancelButton.IsEnabled = true;
            ChangePasswordOldBox.IsEnabled = true;
            ChangePasswordNewBox.IsEnabled = true;
            ChangePasswordConfirmBox.IsEnabled = true;
            UpdateChangePasswordConfirmEnabled();
        }

        if (changeStage == 6) { App.ShowToast(App.GetString("Lock_Locked_Title"), ToastTone.Error); ShowPasswordError(ChangePasswordOldBox, ChangePasswordOldError, App.GetString("Lock_Locked_Title")); return; }
        if (changeStage == 1) { ShowPasswordError(ChangePasswordOldBox, ChangePasswordOldError, App.GetString("Store_Err_WrongPassword")); return; }

        if (changeStage == 7) { ShowPasswordError(ChangePasswordOldBox, ChangePasswordOldError, App.GetString("Store_Err_IoFail")); return; }
        if (changeStage == 8) { ShowPasswordError(ChangePasswordOldBox, ChangePasswordOldError, App.GetString("Store_Err_SecurityMissing")); return; }

        if (changeStage == 2 || changeStage == 3) { FlashTextBox(ChangePasswordConfirmBox); return; }
        if (changeStage == 4)
        {
            FlashTextBox(ChangePasswordConfirmBox);
            return;
        }
        if (changeStage == 5)
        {





            Services.CrashLogger.LogNote("ChangePasswordRollbackFailed", "数据库与密码文件不一致（暂存记录保留，启动时可恢复）");


            App.ShowToast(App.GetString("Setting_PrivacyLock_ChangePwdRollbackFail"), ToastTone.Error);
            return;
        }
        if (WindowsHelloService.IsEnabled())
        {




            _ = System.Threading.Tasks.Task.Run(() => WindowsHelloService.Update(newPw))
                .ContinueWith(t => { if (t.IsFaulted || !t.Result) App.ShowToast(App.GetString("Hello_Update_Fail"), ToastTone.Error); });
        }




        _ = SyncService.RewrapForKeyPasswordChangeAsync(oldPw, newPw)
            .ContinueWith(t =>
            {



                if (t.IsFaulted) { App.ShowToast(App.GetString("Sync_KeyWrap_RewrapFailed"), ToastTone.Error); return; }
                switch (t.Result)
                {
                    case SyncService.RewrapOutcome.SessionTornDown:
                        App.ShowToast(App.GetString("Sync_Status_KeyWrapStale"), ToastTone.Error); break;
                    case SyncService.RewrapOutcome.StateWriteFailed:
                    case SyncService.RewrapOutcome.RoundTripFailed:
                        App.ShowToast(App.GetString("Sync_KeyWrap_RewrapFailed"), ToastTone.Error); break;

                }
            });

        HideChangePasswordDialog();
    }

    private void DisablePrivacyLockButton_Click(object sender, RoutedEventArgs e)
    {


        if (_closeLockVerifyInFlight) return;
        if (_animCloseLock) return;
        _closeLockDialogGen++;
        _animCloseLock = false;
        ClosePrivacyLockPasswordBox.Password = "";
        ClearPasswordError(ClosePrivacyLockPasswordBox, ClosePrivacyLockPasswordError);
        ClosePrivacyLockDialogTransform.ScaleX = 0.94; ClosePrivacyLockDialogTransform.ScaleY = 0.94; ClosePrivacyLockDialogTransform.TranslateY = 24;
        ClosePrivacyLockDialog.Opacity = 0;
        ClosePrivacyLockScrim.Opacity = 0;
        RegisterDialogClamp(ClosePrivacyLockOverlay, ClosePrivacyLockDialog);
        ClosePrivacyLockOverlay.Visibility = Visibility.Visible;
        InstallFocusTrap(ClosePrivacyLockOverlay, ClosePrivacyLockDialog);
        var sb = new Storyboard();
        var si = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(250) };
        Storyboard.SetTarget(si, ClosePrivacyLockScrim); Storyboard.SetTargetProperty(si, "Opacity"); sb.Children.Add(si);
        var di = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(300) };
        Storyboard.SetTarget(di, ClosePrivacyLockDialog); Storyboard.SetTargetProperty(di, "Opacity"); sb.Children.Add(di);
        Motion.AddDialogShowTransform(sb, ClosePrivacyLockDialogTransform);
        sb.Begin();
    }

    private void HideClosePrivacyLockDialog()
    {


        if (_closeLockVerifyInFlight) return;
        if (_animCloseLock) return;
        _closeLockDialogGen++;
        _animCloseLock = true;
        var sb = new Storyboard();
        var so = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(so, ClosePrivacyLockScrim); Storyboard.SetTargetProperty(so, "Opacity"); sb.Children.Add(so);
        var d = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(d, ClosePrivacyLockDialog); Storyboard.SetTargetProperty(d, "Opacity"); sb.Children.Add(d);
        Motion.AddDialogHideTransform(sb, ClosePrivacyLockDialogTransform);
        sb.Completed += (_, _) => { ClosePrivacyLockOverlay.Visibility = Visibility.Collapsed; _animCloseLock = false; ClosePrivacyLockPasswordBox.Password = ""; ClearPasswordError(ClosePrivacyLockPasswordBox, ClosePrivacyLockPasswordError); };
        sb.Begin();
    }

    private void ClosePrivacyLockClose_Click(object sender, RoutedEventArgs e) => HideClosePrivacyLockDialog();

    private void ClosePrivacyLockScrim_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, ClosePrivacyLockScrim)) HideClosePrivacyLockDialog();
    }

    private async void ClosePrivacyLockConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (_closeLockVerifyInFlight) return;
        var oldPw = ClosePrivacyLockPasswordBox.Password;


        if (PasswordService.IsLockoutActive(out _))
        {
            App.ShowToast(App.GetString("Lock_Locked_Title"), ToastTone.Error);
            ShowPasswordError(ClosePrivacyLockPasswordBox, ClosePrivacyLockPasswordError, App.GetString("Lock_Locked_Title"));
            return;
        }



        _closeLockVerifyInFlight = true;
        var confirmButton = sender as Button;
        if (confirmButton != null) confirmButton.IsEnabled = false;
        var openGen = _closeLockDialogGen;
        bool verified;
        try { verified = await System.Threading.Tasks.Task.Run(() => PasswordService.Verify(oldPw)); }
        catch { verified = false; }
        finally
        {
            _closeLockVerifyInFlight = false;
            if (confirmButton != null) confirmButton.IsEnabled = true;
        }


        if (openGen != _closeLockDialogGen) return;
        if (!verified)
        {

            switch (PasswordService.CheckSecurityHealth())
            {
                case PasswordService.SecurityHealth.Ok:
                    PasswordService.RegisterFailedAttempt();
                    if (PasswordService.IsLockoutActive(out _))
                        App.ShowToast(App.GetString("Lock_Locked_Title"), ToastTone.Error);
                    ShowPasswordError(ClosePrivacyLockPasswordBox, ClosePrivacyLockPasswordError, App.GetString("Store_Err_WrongPassword"));
                    break;
                case PasswordService.SecurityHealth.TransientError:
                    ShowPasswordError(ClosePrivacyLockPasswordBox, ClosePrivacyLockPasswordError, App.GetString("Store_Err_IoFail"));
                    break;
                default:
                    ShowPasswordError(ClosePrivacyLockPasswordBox, ClosePrivacyLockPasswordError, App.GetString("Store_Err_SecurityMissing"));
                    break;
            }
            return;
        }
        PasswordService.RegisterSuccessfulAttempt();


        if (openGen != _closeLockDialogGen || _animCloseLock || ClosePrivacyLockOverlay.Visibility != Visibility.Visible) return;
        HideClosePrivacyLockDialog();
        ShowPrivacyLockWarningDialog();
    }









private void ShowPrivacyLockWarningDialog()
    {
        if (_animWarnShow) return;
        _animWarnShow = true;
        _animWarn = false;


        PrivacyLockWarningErrorText.Visibility = Visibility.Collapsed;



        var syncState = Services.SyncService.State;
        var syncPaired = !string.IsNullOrEmpty(syncState.SpaceId) && !string.IsNullOrEmpty(syncState.DeviceId);
        PrivacyLockWarningSyncLossText.Text = App.GetString("Sync_LockOff_KeyWrapLost");
        PrivacyLockWarningSyncLossText.Visibility = syncPaired ? Visibility.Visible : Visibility.Collapsed;
        PrivacyLockWarningDialogTransform.ScaleX = 0.94; PrivacyLockWarningDialogTransform.ScaleY = 0.94; PrivacyLockWarningDialogTransform.TranslateY = 24;
        PrivacyLockWarningDialog.Opacity = 0;
        PrivacyLockWarningScrim.Opacity = 0;
        RegisterDialogClamp(PrivacyLockWarningOverlay, PrivacyLockWarningDialog);
        PrivacyLockWarningOverlay.Visibility = Visibility.Visible;
        InstallFocusTrap(PrivacyLockWarningOverlay, PrivacyLockWarningDialog);
        var sb = new Storyboard();
        var si = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(250) };
        Storyboard.SetTarget(si, PrivacyLockWarningScrim); Storyboard.SetTargetProperty(si, "Opacity"); sb.Children.Add(si);
        var di = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(300) };
        Storyboard.SetTarget(di, PrivacyLockWarningDialog); Storyboard.SetTargetProperty(di, "Opacity"); sb.Children.Add(di);
        Motion.AddDialogShowTransform(sb, PrivacyLockWarningDialogTransform);
        sb.Completed += (_, _) => _animWarnShow = false;
        sb.Begin();
    }

    private void HidePrivacyLockWarningDialog()
    {
        if (_animWarn) return;
        _animWarn = true;
        var sb = new Storyboard();
        var so = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(so, PrivacyLockWarningScrim); Storyboard.SetTargetProperty(so, "Opacity"); sb.Children.Add(so);
        var d = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(d, PrivacyLockWarningDialog); Storyboard.SetTargetProperty(d, "Opacity"); sb.Children.Add(d);
        Motion.AddDialogHideTransform(sb, PrivacyLockWarningDialogTransform);
        sb.Completed += (_, _) => { PrivacyLockWarningOverlay.Visibility = Visibility.Collapsed; _animWarn = false; };
        sb.Begin();
    }

    private void PrivacyLockWarningClose_Click(object sender, RoutedEventArgs e) => HidePrivacyLockWarningDialog();
    private void PrivacyLockWarningKeep_Click(object sender, RoutedEventArgs e) => HidePrivacyLockWarningDialog();

    private void PrivacyLockWarningScrim_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, PrivacyLockWarningScrim)) HidePrivacyLockWarningDialog();
    }

    private void PrivacyLockWarningConfirm_Click(object sender, RoutedEventArgs e)
    {


        if (_animWarn) return;






        var settings = App.Store?.Database.AppSettings;
        var previousLockFlag = settings?.PrivacyLockEnabled ?? false;
        if (settings != null) settings.PrivacyLockEnabled = false;
        if (App.Store?.DisableEncryption() != true)
        {


            if (settings != null) settings.PrivacyLockEnabled = previousLockFlag;
            PrivacyLockWarningErrorText.Visibility = Visibility.Visible;
            return;
        }
        PasswordService.Delete();
        PasswordService.DeleteLockout();
        WindowsHelloService.Disable();
        PersistSetting(s => s.PrivacyLockEnabled = false);
        _isPrivacyLockEnabled = false;
        UpdatePrivacyLockUI();




        App.ApplyStoredSettings();
        HidePrivacyLockWarningDialog();
    }

    public void UpdatePrivacyLockUI()
    {
        PrivacyLockButton.Visibility = _isPrivacyLockEnabled ? Visibility.Collapsed : Visibility.Visible;
        PrivacyLockEnabledPanel.Visibility = _isPrivacyLockEnabled ? Visibility.Visible : Visibility.Collapsed;
        UpdateAutoLockCard();


        MigrateFormatEntryButton.Visibility = App.Store is { IsEncrypted: true } && (App.Store.NeedsFormatMigration || App.Store.NeedsKdfMigration || App.Store.NeedsV5Migration)
            ? Visibility.Visible : Visibility.Collapsed;

        _winHelloEnabled = WindowsHelloService.IsEnabled();
        ApplyToggleState(WindowsHelloButton, _winHelloEnabled);
    }

    private void MigrateFormatEntryButton_Click(object sender, RoutedEventArgs e)
        => App.MainWindow?.ShowMigrateFormatDialog();

    private void CloseBehaviorButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout { MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"] };
        var accentBrush = App.GetBrush("AppTextPrimaryBrush");
        var normalBrush = App.GetBrush("AppTextSecondaryBrush");

        MenuFlyoutItem MakeItem(string text, bool active)
        {
            var item = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = text, Foreground = active ? accentBrush : normalBrush };
            if (active) item.Icon = new FontIcon { Glyph = "\uE73E", FontSize = 12, Foreground = accentBrush };
            return item;
        }


        var trayItem = MakeItem(App.GetString("Setting_ExitBehavior_Tray"), _closeBehavior == "托盘驻留");
        var exitItem = MakeItem(App.GetString("Setting_ExitBehavior_Exit"), _closeBehavior == "直接退出");

        trayItem.Click += (_, _) =>
        {
            _closeBehavior = "托盘驻留";
            UpdateCloseBehaviorButton();
            if (App.MainWindow is { } mw) mw.CloseBehavior = _closeBehavior;



            if (App.MainWindow is { HasTrayIcon: false })
            {
                Services.CrashLogger.LogNote("SettingsPage.CloseBehavior", "tray icon creation failed - rolled back to direct exit");
                _closeBehavior = "直接退出";
                UpdateCloseBehaviorButton();
                if (App.MainWindow is { } rollbackMw) rollbackMw.CloseBehavior = _closeBehavior;
                PersistSetting(s => s.CloseBehavior = _closeBehavior);
                App.ShowToast(App.GetString("Setting_ExitBehavior_TrayFail"), ToastTone.Error);
                return;
            }
            PersistSetting(s => s.CloseBehavior = _closeBehavior);
            App.ShowToast(App.GetString("Common_Toast_Switched"));
        };
        exitItem.Click += (_, _) =>
        {
            _closeBehavior = "直接退出";
            UpdateCloseBehaviorButton();
            if (App.MainWindow is { } mw) mw.CloseBehavior = _closeBehavior;
            PersistSetting(s => s.CloseBehavior = _closeBehavior);
            App.ShowToast(App.GetString("Common_Toast_Switched"));
        };

        menu.Items.Add(trayItem); menu.Items.Add(exitItem);
        menu.ShowAt(CloseBehaviorButton, new Windows.Foundation.Point(0, CloseBehaviorButton.ActualHeight + 4));
    }

    private void LanguageButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout { MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"] };
        var accentBrush = App.GetBrush("AppTextPrimaryBrush");
        var normalBrush = App.GetBrush("AppTextSecondaryBrush");

        MenuFlyoutItem MakeItem(string text, bool active)
        {
            var item = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = text, Foreground = active ? accentBrush : normalBrush };
            if (active) item.Icon = new FontIcon { Glyph = "\uE73E", FontSize = 12, Foreground = accentBrush };
            return item;
        }

        var zhItem = MakeItem(App.GetString("Setting_Language_Auto"), string.IsNullOrEmpty(_currentLanguage));
        var zhItem2 = MakeItem(App.GetString("Setting_Language_Chinese"), _currentLanguage == "zh-CN");
        var twItem = MakeItem(App.GetString("Setting_Language_Traditional"), _currentLanguage == "zh-TW");
        var enItem = MakeItem(App.GetString("Setting_Language_English"), _currentLanguage == "en-US");
        var koItem = MakeItem(App.GetString("Setting_Language_Korean"), _currentLanguage == "ko-KR");
        var jaItem = MakeItem(App.GetString("Setting_Language_Japanese"), _currentLanguage == "ja-JP");

        zhItem.Click += (_, _) => SelectLanguage("");
        zhItem2.Click += (_, _) => SelectLanguage("zh-CN");
        twItem.Click += (_, _) => SelectLanguage("zh-TW");
        enItem.Click += (_, _) => SelectLanguage("en-US");
        koItem.Click += (_, _) => SelectLanguage("ko-KR");
        jaItem.Click += (_, _) => SelectLanguage("ja-JP");

        menu.Items.Add(zhItem); menu.Items.Add(zhItem2); menu.Items.Add(twItem); menu.Items.Add(enItem); menu.Items.Add(koItem); menu.Items.Add(jaItem);
        menu.ShowAt(LanguageButton, new Windows.Foundation.Point(0, LanguageButton.ActualHeight + 4));
    }

    private void SelectLanguage(string lang)
    {
        if (lang == _currentLanguage) return;
        _pendingLanguage = lang;
        ShowLanguageRestartOverlay();
    }

    private void ShowLanguageRestartOverlay()
    {
        _languageRestartHiding = false;
        if (_languageRestartAnimating) return;
        _languageRestartAnimating = true;
        LanguageRestartScrim.Opacity = 0;

        LanguageRestartDialog.Opacity = 0;

        LanguageRestartDialogTransform.ScaleX = 0.94; LanguageRestartDialogTransform.ScaleY = 0.94; LanguageRestartDialogTransform.TranslateY = 24;
        RegisterDialogClamp(LanguageRestartOverlay, LanguageRestartDialog);
        LanguageRestartOverlay.Visibility = Visibility.Visible;
        InstallFocusTrap(LanguageRestartOverlay, LanguageRestartDialog);
        var sb = new Storyboard();
        var sa = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(250) };
        Storyboard.SetTarget(sa, LanguageRestartScrim); Storyboard.SetTargetProperty(sa, "Opacity");
        sb.Children.Add(sa);
        var da = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(300) };
        Storyboard.SetTarget(da, LanguageRestartDialog); Storyboard.SetTargetProperty(da, "Opacity");
        sb.Children.Add(da);
        Motion.AddDialogShowTransform(sb, LanguageRestartDialogTransform);
        sb.Completed += (_, _) => _languageRestartAnimating = false;
        sb.Begin();
    }

    private void HideLanguageRestartOverlay()
    {


        if (_languageRestartHiding) return;
        _languageRestartHiding = true;
        var sb = new Storyboard();
        var sa = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(sa, LanguageRestartScrim); Storyboard.SetTargetProperty(sa, "Opacity");
        sb.Children.Add(sa);
        var da = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(da, LanguageRestartDialog); Storyboard.SetTargetProperty(da, "Opacity");
        sb.Children.Add(da);
        Motion.AddDialogHideTransform(sb, LanguageRestartDialogTransform);
        sb.Completed += (_, _) => { LanguageRestartOverlay.Visibility = Visibility.Collapsed; _languageRestartHiding = false; };
        sb.Begin();
    }

    private async void LanguageRestartConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (_restarting) return;
        _restarting = true;


        if (await MainWindow.FlushPendingEditorForRestartAsync()) { _restarting = false; return; }

        if (LanguageRestartOverlay.Visibility != Visibility.Visible) { _restarting = false; return; }
        if (_pendingLanguage == null) { _restarting = false; return; }
        var pendingLanguage = _pendingLanguage;

        var oldLanguage = _currentLanguage;
        _currentLanguage = pendingLanguage;
        _pendingLanguage = null;
        UpdateLanguageButton();
        HideLanguageRestartOverlay();

        if (App.Store is { } ls)
        {
            ls.Database.AppSettings.AppLanguage = _currentLanguage;
            if (!ls.SaveSync())
            {
                _restarting = false;
                _currentLanguage = oldLanguage;
                ls.Database.AppSettings.AppLanguage = oldLanguage;
                UpdateLanguageButton();
                return;
            }
        }
        Services.StickySync.UpdateLanguage(string.IsNullOrEmpty(_currentLanguage) ? App.ResolveSystemLanguage() : _currentLanguage);
        App.SaveLanguageHint(_currentLanguage);



        RestartAppNow();
    }

    private void LanguageRestartCancel_Click(object sender, RoutedEventArgs e)
    {
        _pendingLanguage = null;
        HideLanguageRestartOverlay();
    }

    private void LanguageRestartClose_Click(object sender, RoutedEventArgs e)
    {
        _pendingLanguage = null;
        HideLanguageRestartOverlay();
    }

    private void LanguageRestartScrim_Tapped(object sender, TappedRoutedEventArgs e)
    {
        _pendingLanguage = null;
        HideLanguageRestartOverlay();
    }

    private void UpdateLanguageButton()
    {
        var text = string.IsNullOrEmpty(_currentLanguage)
            ? App.GetString("Setting_Language_Auto")
            : _currentLanguage switch
            {
                "en-US" => App.GetString("Setting_Language_English"),
                "zh-TW" => App.GetString("Setting_Language_Traditional"),
                "ko-KR" => App.GetString("Setting_Language_Korean"),
                "ja-JP" => App.GetString("Setting_Language_Japanese"),
                _ => App.GetString("Setting_Language_Chinese"),
            };
        ((TextBlock)LanguageButton.Content).Text = text;
    }

    private void UpdateCloseBehaviorButton()
    {
        bool on = _closeBehavior == "托盘驻留";
        ((TextBlock)CloseBehaviorButton.Content).Text = on ? App.GetString("Setting_ExitBehavior_Tray") : App.GetString("Setting_ExitBehavior_Exit");
        ApplyToggleState(CloseBehaviorButton, on);
    }




    private void UpdateAutoLockCard()
    {
        var settings = App.Store?.Database.AppSettings;
        if (settings == null) return;
        _autoLockOnSystemLock = settings.AutoLockOnSystemLock;
        _autoLockSeconds = settings.AutoLockSeconds;

        AutoLockCard.Visibility = _isPrivacyLockEnabled ? Visibility.Visible : Visibility.Collapsed;
        AutoLockTitleText.Text = App.GetString("Setting_AutoLock_Title");
        AutoLockSyncConfirmTitleText.Text = App.GetString("Setting_AutoLock_SyncConfirm_Title");
        AutoLockSyncConfirmMessageText.Text = App.GetString("Setting_AutoLock_SyncConfirm_Desc");
        AutoLockSyncConfirmCancelText.Text = App.GetString("Common_Button_Cancel");
        AutoLockSyncConfirmOkText.Text = App.GetString("Setting_AutoLock_SyncConfirm_Ok");

        ApplyToggleState(SyncLockButton, _autoLockOnSystemLock);
        SyncLockButtonText.Text = App.GetString("Setting_AutoLock_Sync");

        ApplyToggleState(AutoLockButton, _autoLockSeconds > 0);
        AutoLockButtonText.Text = _autoLockSeconds > 0


            ? (_autoLockSeconds < 60
                ? string.Format(App.GetString("Setting_AutoLock_Seconds"), _autoLockSeconds)
                : string.Format(App.GetString("Setting_AutoLock_Minutes"), _autoLockSeconds / 60))
            : App.GetString("Setting_AutoLock_Never");


        QuickCaptureTitleText.Text = App.GetString("Setting_QuickCapture");


        QuickCaptureInfoTitleText.Text = App.GetString("Setting_QuickCapture");
        QuickCaptureInfoMessageText.Text = App.GetString("Setting_QuickCapture_Desc");
        QuickCaptureInfoCancelText.Text = App.GetString("Common_Button_Cancel");
        QuickCaptureInfoOkText.Text = App.GetString("Common_Button_Confirm");
        ApplyQuickCaptureState();
    }

    private void ApplyQuickCaptureState()
    {
        var s = App.Store?.Database.AppSettings;
        bool on = s?.QuickCaptureEnabled ?? false;
        ApplyToggleState(QuickCaptureSwitchButton, on);
        QuickCaptureSwitchText.Text = App.GetString(on ? "Setting_QuickCapture_On" : "Setting_QuickCapture_Off");

        QuickCaptureHotkeyButton.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        ApplyToggleState(QuickCaptureHotkeyButton, false);
        QuickCaptureHotkeyText.Text = s?.QuickCaptureHotkey switch
        {
            "CtrlAltN" => "Ctrl+Alt+N",
            "AltN" => "Alt+N",
            "CtrlShiftSpace" => "Ctrl+Shift+Space",
            _ => "Ctrl+Shift+N"
        };
    }

    private void QuickCaptureSwitchButton_Click(object sender, RoutedEventArgs e)
    {


        var menu = new MenuFlyout { MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"] };
        var accentBrush = App.GetBrush("AppTextPrimaryBrush");
        var normalBrush = App.GetBrush("AppTextSecondaryBrush");
        var on = App.Store?.Database.AppSettings?.QuickCaptureEnabled ?? false;
        MenuFlyoutItem MakeItem(string text, bool active)
        {
            var item = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = text, Foreground = active ? accentBrush : normalBrush };
            if (active) item.Icon = new FontIcon { Glyph = "\uE73E", FontSize = 12, Foreground = accentBrush };
            return item;
        }
        var onItem = MakeItem(App.GetString("Setting_QuickCapture_On"), on);
        var offItem = MakeItem(App.GetString("Setting_QuickCapture_Off"), !on);
        onItem.Click += (_, _) => ShowQuickCaptureInfoDialog();
        offItem.Click += (_, _) => SetQuickCaptureEnabled(false);
        menu.Items.Add(onItem); menu.Items.Add(offItem);
        menu.ShowAt(QuickCaptureSwitchButton, new Windows.Foundation.Point(0, QuickCaptureSwitchButton.ActualHeight + 4));
    }

    private bool SetQuickCaptureEnabled(bool on)
    {
        var s = App.Store?.Database.AppSettings; if (s == null) return false;
        if (on == s.QuickCaptureEnabled) return true;
        var previous = s.QuickCaptureEnabled;
        s.QuickCaptureEnabled = on;
        if (on)
        {


            if (App.MainWindow?.ApplyQuickCaptureHotkey() != true)
            {
                s.QuickCaptureEnabled = previous;
                ApplyQuickCaptureState();

                if (previous) App.MainWindow?.ApplyQuickCaptureHotkey();
                _ = App.Store?.SaveSync();
                return false;
            }
        }
        else
        {
            App.MainWindow?.ApplyQuickCaptureHotkey();
        }
        ApplyQuickCaptureState();
        _ = App.Store?.SaveAsync();
        return true;
    }

    private void ShowQuickCaptureInfoDialog()
    {
        _animQuickCaptureInfo = false;
        ShowOverlay(QuickCaptureInfoOverlay, QuickCaptureInfoDialog, QuickCaptureInfoDialogTransform);
    }
    private void HideQuickCaptureInfoDialog()
    {
        if (_animQuickCaptureInfo) return;
        _animQuickCaptureInfo = true;
        HideOverlay(QuickCaptureInfoOverlay, QuickCaptureInfoDialog, QuickCaptureInfoDialogTransform, () => _animQuickCaptureInfo = false);
    }
    private void QuickCaptureInfoClose_Click(object sender, RoutedEventArgs e) => HideQuickCaptureInfoDialog();
    private void QuickCaptureInfoCancel_Click(object sender, RoutedEventArgs e) => HideQuickCaptureInfoDialog();
    private void QuickCaptureInfoScrim_Tapped(object sender, TappedRoutedEventArgs e)
    { if (ReferenceEquals(e.OriginalSource, QuickCaptureInfoScrim)) HideQuickCaptureInfoDialog(); }
    private void QuickCaptureInfoOk_Click(object sender, RoutedEventArgs e)
    {

        var enabled = SetQuickCaptureEnabled(true);
        HideQuickCaptureInfoDialog();
        if (enabled) App.ShowToast(App.GetString("Common_Toast_Created"));
    }

    private void QuickCaptureHotkeyButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout { MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"] };
        var accentBrush = App.GetBrush("AppTextPrimaryBrush");
        var normalBrush = App.GetBrush("AppTextSecondaryBrush");
        var current = App.Store?.Database.AppSettings?.QuickCaptureHotkey;
        foreach (var (id, label) in new[] { ("CtrlShiftN", "Ctrl+Shift+N"), ("CtrlAltN", "Ctrl+Alt+N"), ("AltN", "Alt+N"), ("CtrlShiftSpace", "Ctrl+Shift+Space") })
        {
            var mi = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = label };
            mi.Foreground = current == id ? accentBrush : normalBrush;
            mi.Click += (_, _) =>
            {
                var s = App.Store?.Database.AppSettings; if (s == null) return;
                var previous = s.QuickCaptureHotkey;
                s.QuickCaptureHotkey = id;
                ApplyQuickCaptureState();


                if (App.MainWindow?.ApplyQuickCaptureHotkey() != true)
                {
                    s.QuickCaptureHotkey = previous;
                    ApplyQuickCaptureState();
                    App.MainWindow?.ApplyQuickCaptureHotkey();
                    _ = App.Store?.SaveSync();
                    return;
                }
                _ = App.Store?.SaveAsync();
            };
            menu.Items.Add(mi);
        }
        menu.ShowAt(QuickCaptureHotkeyButton, new Windows.Foundation.Point(0, QuickCaptureHotkeyButton.ActualHeight + 4));
    }



    private void SyncLockButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout { MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"] };
        var accentBrush = App.GetBrush("AppTextPrimaryBrush");
        var normalBrush = App.GetBrush("AppTextSecondaryBrush");
        MenuFlyoutItem MakeItem(string text, bool active)
        {
            var item = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = text, Foreground = active ? accentBrush : normalBrush };
            if (active) item.Icon = new FontIcon { Glyph = "\uE73E", FontSize = 12, Foreground = accentBrush };
            return item;
        }
        var onItem = MakeItem(App.GetString("Setting_Autostart_On"), _autoLockOnSystemLock);
        var offItem = MakeItem(App.GetString("Setting_Autostart_Off"), !_autoLockOnSystemLock);
        onItem.Click += (_, _) => ShowAutoLockSyncConfirmDialog();
        offItem.Click += (_, _) => { _autoLockOnSystemLock = false; PersistAutoLock(); UpdateAutoLockCard(); App.ShowToast(App.GetString("Common_Toast_Switched")); };
        menu.Items.Add(onItem); menu.Items.Add(offItem);
        menu.ShowAt(SyncLockButton, new Windows.Foundation.Point(0, SyncLockButton.ActualHeight + 4));
    }

    private void AutoLockButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout { MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"] };
        var accentBrush = App.GetBrush("AppTextPrimaryBrush");
        var normalBrush = App.GetBrush("AppTextSecondaryBrush");

        var options = new (string Label, int Seconds)[] {
            (App.GetString("Setting_AutoLock_Never"), 0),
            (string.Format(App.GetString("Setting_AutoLock_Seconds"), 30), 30),
            (string.Format(App.GetString("Setting_AutoLock_Minutes"), 1), 60),
            (string.Format(App.GetString("Setting_AutoLock_Minutes"), 5), 300),
            (string.Format(App.GetString("Setting_AutoLock_Minutes"), 10), 600),
            (string.Format(App.GetString("Setting_AutoLock_Minutes"), 30), 1800),
            (string.Format(App.GetString("Setting_AutoLock_Minutes"), 60), 3600),
        };
        foreach (var opt in options)
        {
            var item = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = opt.Label, Foreground = _autoLockSeconds == opt.Seconds ? accentBrush : normalBrush };
            if (_autoLockSeconds == opt.Seconds) item.Icon = new FontIcon { Glyph = "\uE73E", FontSize = 12, Foreground = accentBrush };
            var sec = opt.Seconds;
            item.Click += (_, _) => { _autoLockSeconds = sec; PersistAutoLock(); UpdateAutoLockCard(); App.ShowToast(App.GetString("Common_Toast_Switched")); };
            menu.Items.Add(item);
        }
        menu.ShowAt(AutoLockButton, new Windows.Foundation.Point(0, AutoLockButton.ActualHeight + 4));
    }

    private void PersistAutoLock()
    {
        var settings = App.Store?.Database.AppSettings;
        if (settings == null) return;
        settings.AutoLockOnSystemLock = _autoLockOnSystemLock;
        settings.AutoLockSeconds = _autoLockSeconds;
        App.Store?.SaveAsync();
    }


    private void ShowAutoLockSyncConfirmDialog()
    {
        _animAutoLockSync = false;
        ShowOverlay(AutoLockSyncConfirmOverlay, AutoLockSyncConfirmDialog, AutoLockSyncConfirmDialogTransform);
    }
    private void HideAutoLockSyncConfirmDialog()
    {
        if (_animAutoLockSync) return;
        _animAutoLockSync = true;
        HideOverlay(AutoLockSyncConfirmOverlay, AutoLockSyncConfirmDialog, AutoLockSyncConfirmDialogTransform, () => _animAutoLockSync = false);
    }
    private void AutoLockSyncConfirmClose_Click(object sender, RoutedEventArgs e) => HideAutoLockSyncConfirmDialog();
    private void AutoLockSyncConfirmCancel_Click(object sender, RoutedEventArgs e) => HideAutoLockSyncConfirmDialog();
    private void AutoLockSyncConfirmScrim_Tapped(object sender, TappedRoutedEventArgs e)
    { if (ReferenceEquals(e.OriginalSource, AutoLockSyncConfirmScrim)) HideAutoLockSyncConfirmDialog(); }
    private void AutoLockSyncConfirmOk_Click(object sender, RoutedEventArgs e)
    {
        _autoLockOnSystemLock = true;
        PersistAutoLock(); UpdateAutoLockCard();
        App.ShowToast(App.GetString("Common_Toast_Switched"));
        HideAutoLockSyncConfirmDialog();
    }



    private bool _winHelloEnabled;

    private void WindowsHelloButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout { MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"] };
        var accentBrush = App.GetBrush("AppTextPrimaryBrush");
        var normalBrush = App.GetBrush("AppTextSecondaryBrush");

        MenuFlyoutItem MakeItem(string text, bool active)
        {
            var item = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = text, Foreground = active ? accentBrush : normalBrush };
            if (active) item.Icon = new FontIcon { Glyph = "\uE73E", FontSize = 12, Foreground = accentBrush };
            return item;
        }

        var onItem = MakeItem(App.GetString("Setting_Autostart_On"), _winHelloEnabled);
        var offItem = MakeItem(App.GetString("Setting_Autostart_Off"), !_winHelloEnabled);
        onItem.Click += (_, _) => SetWinHelloEnabled(true);
        offItem.Click += (_, _) => SetWinHelloEnabled(false);

        menu.Items.Add(onItem); menu.Items.Add(offItem);
        menu.ShowAt(WindowsHelloButton, new Windows.Foundation.Point(0, WindowsHelloButton.ActualHeight + 4));
    }

    private void SetWinHelloEnabled(bool enabled)
    {
        if (enabled)
        {
            if (_winHelloEnabled) return;
            ShowWindowsHelloDialog();
            _ = StartWinHelloEnableAsync().ContinueWith(t => System.Diagnostics.Debug.WriteLine($"WinHello enable failed: {t.Exception}"), System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted);
            return;
        }

        if (WindowsHelloService.Disable())
        {
            _winHelloEnabled = false;
            ApplyToggleState(WindowsHelloButton, false);
        }
        else
        {
            _winHelloEnabled = true;
            ApplyToggleState(WindowsHelloButton, true);
            App.ShowToast(App.GetString("Hello_Disable_Fail"), ToastTone.Error);
        }
    }






    private async Task StartWinHelloEnableAsync()
    {
        var gen = _winHelloGen;
        if (_winHelloFlowGen == gen) return;
        _winHelloFlowGen = gen;
        var ct = _winHelloCts?.Token ?? System.Threading.CancellationToken.None;
        try
        {
        if (!await WindowsHelloService.IsAvailableAsync()) return;
        if (!IsWinHelloFlowCurrent(gen, ct)) return;

        var result = await WindowsHelloService.RequestVerificationAsync(App.GetString("Lock_WinHello_VerifyMsg"));
        if (!IsWinHelloFlowCurrent(gen, ct)) return;
        if (result != UserConsentVerificationResult.Verified) return;

        var pw = App.Store?.Password;


        bool enabled = false;
        if (!string.IsNullOrEmpty(pw))
            enabled = await System.Threading.Tasks.Task.Run(() => WindowsHelloService.Enable(pw!));
        if (!IsWinHelloFlowCurrent(gen, ct))
        {



            if (enabled && _winHelloFlowGen == gen)
                await System.Threading.Tasks.Task.Run(() => WindowsHelloService.Disable());
            return;
        }
        if (!enabled) return;

        _winHelloEnabled = true;
        ApplyToggleState(WindowsHelloButton, true);
        HideWindowsHelloDialog();
        }
        finally { if (_winHelloFlowGen == gen) _winHelloFlowGen = 0; }
    }


    private bool IsWinHelloFlowCurrent(int gen, System.Threading.CancellationToken ct)
        => gen == _winHelloGen && !ct.IsCancellationRequested
           && WindowsHelloOverlay.Visibility == Visibility.Visible;

    private bool _animWinHello;
    private int _winHelloGen;
    private System.Threading.CancellationTokenSource? _winHelloCts;
    private int _winHelloFlowGen;

    private void ShowWindowsHelloDialog()
    {


        _winHelloGen++;
        _winHelloCts?.Cancel();
        _winHelloCts?.Dispose();
        _winHelloCts = new System.Threading.CancellationTokenSource();
        _animWinHello = false;
        WindowsHelloDialogTransform.ScaleX = 0.94; WindowsHelloDialogTransform.ScaleY = 0.94; WindowsHelloDialogTransform.TranslateY = 24;
        WindowsHelloDialog.Opacity = 0;
        WindowsHelloScrim.Opacity = 0;
        RegisterDialogClamp(WindowsHelloOverlay, WindowsHelloDialog);
        WindowsHelloOverlay.Visibility = Visibility.Visible;
        InstallFocusTrap(WindowsHelloOverlay, WindowsHelloDialog);
        var sb = new Storyboard();
        var si = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(250) };
        Storyboard.SetTarget(si, WindowsHelloScrim); Storyboard.SetTargetProperty(si, "Opacity"); sb.Children.Add(si);
        var di = new DoubleAnimation { To = 1, Duration = TimeSpan.FromMilliseconds(300) };
        Storyboard.SetTarget(di, WindowsHelloDialog); Storyboard.SetTargetProperty(di, "Opacity"); sb.Children.Add(di);
        Motion.AddDialogShowTransform(sb, WindowsHelloDialogTransform);
        sb.Begin();
    }

    private void HideWindowsHelloDialog()
    {

        _winHelloGen++;
        _winHelloCts?.Cancel();
        _winHelloCts?.Dispose();
        _winHelloCts = null;
        if (_animWinHello) return;
        _animWinHello = true;
        var sb = new Storyboard();
        var so = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(so, WindowsHelloScrim); Storyboard.SetTargetProperty(so, "Opacity"); sb.Children.Add(so);
        var d = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(200) };
        Storyboard.SetTarget(d, WindowsHelloDialog); Storyboard.SetTargetProperty(d, "Opacity"); sb.Children.Add(d);
        Motion.AddDialogHideTransform(sb, WindowsHelloDialogTransform);
        sb.Completed += (_, _) =>
        {
            WindowsHelloOverlay.Visibility = Visibility.Collapsed;
            _animWinHello = false;

            if (!_winHelloEnabled) ApplyToggleState(WindowsHelloButton, false);
        };
        sb.Begin();
    }

    private void WindowsHelloClose_Click(object sender, RoutedEventArgs e) => HideWindowsHelloDialog();

    private void WindowsHelloScrim_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, WindowsHelloScrim)) HideWindowsHelloDialog();
    }

    private void WindowsHelloGotoSettings_Click(object sender, RoutedEventArgs e)
    {


        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:signinoptions") { UseShellExecute = true }); }
        catch (Exception ex)
        {
            App.ShowToast(App.GetString("Connect_DeployHelp_Fail"), ToastTone.Error);
            Services.CrashLogger.LogNote("SettingsPage.WindowsHelloGotoSettings", ex.Message);
        }
    }




    private void WebsiteButton_Click(object sender, RoutedEventArgs e)
    {


        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://novara.xin") { UseShellExecute = true }); }
        catch (Exception ex)
        {
            App.ShowToast(App.GetString("Connect_DeployHelp_Fail"), ToastTone.Error);
            Services.CrashLogger.LogNote("SettingsPage.WebsiteButton", ex.Message);
        }
    }


    private const string EasterEggUrl = "https://novara.xin/easteregg.html";


    private void Footer_Tapped(object sender, Microsoft.UI.Xaml.Input.TappedRoutedEventArgs e)
    {

        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(EasterEggUrl) { UseShellExecute = true }); }
        catch (Exception ex)
        {
            App.ShowToast(App.GetString("Connect_DeployHelp_Fail"), ToastTone.Error);
            Services.CrashLogger.LogNote("SettingsPage.Footer_Tapped", ex.Message);
        }
    }

    private async void SetPasswordConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (_animSetPwd) return;
        if (_setPwdInFlight) return;
        var pw = SetPasswordBox.Password;
        var confirm = SetPasswordConfirmBox.Password;

        if (pw.Length < 6)
        {
            FlashTextBox(SetPasswordBox);
            return;
        }
        if (confirm.Length < 6)
        {
            FlashTextBox(SetPasswordConfirmBox);
            return;
        }
        if (pw != confirm)
        {
            FlashTextBox(SetPasswordConfirmBox);
            return;
        }



        _setPwdInFlight = true;
        SetPasswordConfirmButton.IsEnabled = false;
        SetPasswordCancelButton.IsEnabled = false;
        SetPasswordBox.IsEnabled = false;
        SetPasswordConfirmBox.IsEnabled = false;
        var pwAtStart = pw;
        var confirmAtStart = confirm;
        bool created = false, encrypted = false;



        var settingsForLock = App.Store?.Database.AppSettings;
        var previousLockFlag = settingsForLock?.PrivacyLockEnabled ?? false;
        try
        {

            bool sameAsSpace;
            try { sameAsSpace = await System.Threading.Tasks.Task.Run(() => SealService.Current.MatchesSpacePassword(pw)); }
            catch { sameAsSpace = false; }
            if (sameAsSpace)
            {
                App.ShowToast(App.GetString("Seal_MainPwd_SameAsSpace"), ToastTone.Error);
                FlashTextBox(SetPasswordBox);
                return;
            }

            if (SetPasswordBox.Password != pwAtStart || SetPasswordConfirmBox.Password != confirmAtStart)
            {
                App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
                return;
            }
            if (settingsForLock != null) settingsForLock.PrivacyLockEnabled = true;




            var outcome = await System.Threading.Tasks.Task.Run(() =>
            {
                if (!PasswordService.Create(pw)) return (Created: false, Encrypted: false);
                return (Created: true, Encrypted: App.Store?.EnableEncryption(pw) == true);
            });
            created = outcome.Created;
            encrypted = outcome.Encrypted;
        }
        catch { created = false; encrypted = false; }
        finally
        {
            _setPwdInFlight = false;
            SetPasswordCancelButton.IsEnabled = true;
            SetPasswordBox.IsEnabled = true;
            SetPasswordConfirmBox.IsEnabled = true;
            UpdateSetPasswordConfirmEnabled();
        }

        if (!created)
        {
            if (settingsForLock != null) settingsForLock.PrivacyLockEnabled = previousLockFlag;
            FlashTextBox(SetPasswordBox);
            return;
        }
        PasswordService.SetLockoutEnabled(SetPasswordLockoutCheckBox.IsChecked == true);
        if (!encrypted)
        {
            if (settingsForLock != null) settingsForLock.PrivacyLockEnabled = previousLockFlag;


            PasswordService.Delete();
            PasswordService.DeleteLockout();
            FlashTextBox(SetPasswordBox);
            FlashTextBox(SetPasswordConfirmBox);
            return;
        }
        PersistSetting(s => s.PrivacyLockEnabled = true);
        _isPrivacyLockEnabled = true;
        UpdatePrivacyLockUI();




        App.ApplyStoredSettings();
        HideSetPasswordDialog();
    }

    private bool _animSetPwd;
    private bool _setPwdInFlight;
    private bool _changePwdInFlight;
    private bool _animChangePwd;
    private bool _animCloseLock;
    private bool _closeLockVerifyInFlight;
    private int _closeLockDialogGen;
    private bool _animWarn;
    private bool _animWarnShow;


    private static string ThemeLabel(string theme) => theme switch
    {
        "深色模式" => App.GetString("Setting_Theme_Dark"),
        "浅色模式" => App.GetString("Setting_Theme_Light"),
        "跟随系统" => App.GetString("Setting_Theme_System"),
        _ when PaperTheme.TryGetLabelKey(theme, out var key) => App.GetString(key),
        _ => theme
    };

    private void UpdateThemeButton()
    {
        ((TextBlock)ThemeButton.Content).Text = ThemeLabel(_currentTheme);
        ApplyToggleState(ThemeButton, _currentTheme != "跟随系统");
    }

    private void WelcomeOnLaunchButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout { MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"] };
        var accentBrush = App.GetBrush("AppTextPrimaryBrush");
        var normalBrush = App.GetBrush("AppTextSecondaryBrush");

        MenuFlyoutItem MakeItem(string text, bool active)
        {
            var item = new MenuFlyoutItem { Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"], Text = text, Foreground = active ? accentBrush : normalBrush };
            if (active) item.Icon = new FontIcon { Glyph = "\uE73E", FontSize = 12, Foreground = accentBrush };
            return item;
        }

        var onItem = MakeItem(App.GetString("Setting_Autostart_On"), _welcomeOnLaunch);
        var offItem = MakeItem(App.GetString("Setting_Autostart_Off"), !_welcomeOnLaunch);
        onItem.Click += (_, _) => { if (_welcomeOnLaunch) return; _welcomeOnLaunch = true; PersistSetting(s => s.WelcomeOnLaunch = true); UpdateWelcomeButton(); App.ShowToast(App.GetString("Common_Toast_Switched")); };
        offItem.Click += (_, _) => { if (!_welcomeOnLaunch) return; _welcomeOnLaunch = false; PersistSetting(s => s.WelcomeOnLaunch = false); UpdateWelcomeButton(); App.ShowToast(App.GetString("Common_Toast_Switched")); };

        menu.Items.Add(onItem); menu.Items.Add(offItem);
        menu.ShowAt(WelcomeOnLaunchButton, new Windows.Foundation.Point(0, WelcomeOnLaunchButton.ActualHeight + 4));
    }

    private void UpdateWelcomeButton()
    {
        ((TextBlock)WelcomeOnLaunchButton.Content).Text = _welcomeOnLaunch
            ? App.GetString("Setting_Autostart_On")
            : App.GetString("Setting_Autostart_Off");
        ApplyToggleState(WelcomeOnLaunchButton, _welcomeOnLaunch);
    }


    private string _edgeMenuSide = "左侧";

    private void EdgeMenuSideButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout();
        menu.MenuFlyoutPresenterStyle = (Style)Application.Current.Resources["GlassMenuFlyoutPresenterStyle"];
        void AddItem(string textKey, string side)
        {
            bool active = _edgeMenuSide == side;
            var item = new MenuFlyoutItem
            {
                Style = (Style)Application.Current.Resources["GlassMenuFlyoutItemStyle"],
                Text = App.GetString(textKey),
                Foreground = active ? App.GetBrush("AppTextPrimaryBrush") : App.GetBrush("AppTextSecondaryBrush")
            };
            if (active) item.Icon = new FontIcon { Glyph = "\uE73E", FontSize = 12, Foreground = App.GetBrush("AppTextPrimaryBrush") };
            item.Click += (_, _) =>
            {
                if (_edgeMenuSide == side) return;
                _edgeMenuSide = side;
                PersistSetting(s => s.EdgeMenuSide = side);
                UpdateEdgeMenuButton();
                App.MainWindow?.ApplyEdgeMenuSide(_edgeMenuSide);
                App.ShowToast(App.GetString("Common_Toast_Switched"));
            };
            menu.Items.Add(item);
        }
        AddItem("EdgeMenu_Left", "左侧");
        AddItem("EdgeMenu_Right", "右侧");
        menu.ShowAt(EdgeMenuSideButton, new Windows.Foundation.Point(0, EdgeMenuSideButton.ActualHeight + 4));
    }

    private void UpdateEdgeMenuButton()
    {
        EdgeMenuSideText.Text = App.GetString(_edgeMenuSide == "右侧" ? "EdgeMenu_Right" : "EdgeMenu_Left");
    }





    private Novara.Services.UpdateService.LatestRelease? _latestRelease;
    private System.Threading.CancellationTokenSource? _updateDownloadCts;
    private bool _updateBusy;
    private bool _updateDownloading;
    private bool _suppressAutoCheckEvent;



    public static Novara.Services.UpdateService.LatestRelease? PendingAutoUpdateRelease;

    private async void UpdateCheckButton_Click(object sender, RoutedEventArgs e)
    {
        if (_updateBusy) return;
        _updateBusy = true;
        try
        {
            var result = await Novara.Services.UpdateService.CheckLatestAsync(System.Threading.CancellationToken.None);
            if (result.Error != null)
            {
                if (result.Error != "cancelled")
                {

                    Novara.Services.CrashLogger.LogNote("UpdateCheck", result.Error);
                    App.ShowToast(string.Format(App.GetString("Update_Fail_Check"), LocalizeUpdateError(result.Error)), ToastTone.Error);
                }
                return;
            }
            Services.UpdateAutoCheckService.NotifyManualCheckSucceeded();


            if (!IsLoaded) return;
            if (result.Latest == null || !result.HasNewer)
            {
                RefreshUpdateDot();
                UpdateUpToDateTitleText.Text = App.GetString("Update_Latest_Title");
                UpdateUpToDateBodyText.Text = string.Format(App.GetString("Update_Latest_Body"), Novara.Services.UpdateService.CurrentVersion);
                UpdateUpToDateCloseText.Text = App.GetString("Update_Btn_Cancel");

                _suppressAutoCheckEvent = true;
                UpdateAutoCheckCheckBox.Content = App.GetString("Update_AutoCheck_Label");
                UpdateAutoCheckCheckBox.IsChecked = App.Store is { IsLoaded: true } s && s.Database.AppSettings.AutoCheckUpdates;
                _suppressAutoCheckEvent = false;
                RegisterDialogClamp(UpdateUpToDateOverlay, UpdateUpToDateDialog);
                ShowOverlay(UpdateUpToDateOverlay, UpdateUpToDateDialog, UpdateUpToDateDialogTransform);
                return;
            }
            _latestRelease = result.Latest;


            UpdateNewTitleText.Text = string.Format(App.GetString("Update_New_Title"), Novara.Services.UpdatePolicy.FormatDisplayVersion(_latestRelease.Version));
            UpdateNewDateText.Text = string.IsNullOrEmpty(_latestRelease.Date) ? "" : string.Format(App.GetString("Update_New_Date"), _latestRelease.Date);
            var lang = App.CurrentLanguage;
            var notes = (lang == "zh-CN" || lang == "zh-TW")
                ? (_latestRelease.NotesZh ?? _latestRelease.NotesEn)
                : (_latestRelease.NotesEn ?? _latestRelease.NotesZh);
            UpdateNotesText.Text = notes ?? "";
            ResetUpdateInstallUi();
            RegisterDialogClamp(UpdateDialogOverlay, UpdateDialog);
            ShowOverlay(UpdateDialogOverlay, UpdateDialog, UpdateDialogTransform);




            _dialogScrollFit.Fit(UpdateNotesScroll, 250, SettingsRoot.ActualHeight);
        }
        catch (Exception ex)
        {
            Novara.Services.CrashLogger.LogNote("UpdateCheck", ex.Message);
            App.ShowToast(string.Format(App.GetString("Update_Fail_Check"), LocalizeUpdateError(ex.Message)), ToastTone.Error);
        }
        finally
        {
            _updateBusy = false;
        }
    }


    private static string LocalizeUpdateError(string error)
    {
        if (string.Equals(error, "timeout", StringComparison.OrdinalIgnoreCase)
            || error.StartsWith("network:", StringComparison.OrdinalIgnoreCase))
            return App.GetString("Update_Err_Network");
        if (error.Contains("http:", StringComparison.OrdinalIgnoreCase))
        {
            if (error.Contains("http:404", StringComparison.OrdinalIgnoreCase)) return App.GetString("Update_Err_NotFound");
            if (error.Contains("http:401", StringComparison.OrdinalIgnoreCase)
                || error.Contains("http:403", StringComparison.OrdinalIgnoreCase))
                return App.GetString("Update_Err_Forbidden");
            if (error.Contains("http:429", StringComparison.OrdinalIgnoreCase)
                || error.Contains("http:5", StringComparison.OrdinalIgnoreCase))
                return App.GetString("Update_Err_Server");
        }
        if (error.Contains("signature", StringComparison.OrdinalIgnoreCase)
            || error.Contains("manifest", StringComparison.OrdinalIgnoreCase)
            || error.Contains("json", StringComparison.OrdinalIgnoreCase))
            return App.GetString("Update_Err_BadData");
        return App.GetString("Update_Err_Generic");
    }

    private void UpdateUpgrade_Click(object sender, RoutedEventArgs e) => StartUpdateDownload();



    private async void StartUpdateDownload()
    {
        if (_latestRelease == null || _updateBusy) return;
        _updateBusy = true;
        UpdateInstallButton.IsEnabled = false;
        UpdateProgressBar.Visibility = Visibility.Visible;
        UpdateStatusText.Visibility = Visibility.Visible;
        _dialogScrollFit.Fit(UpdateNotesScroll, 300, SettingsRoot.ActualHeight);
        UpdateProgressBar.Value = 0;
        UpdateStatusText.Text = string.Format(App.GetString("Update_Downloading"), 0);
        _updateDownloadCts = new System.Threading.CancellationTokenSource();
        _updateDownloading = true;
        try
        {
            var progress = new Progress<double>(v =>
            {
                UpdateProgressBar.Value = v;
                UpdateStatusText.Text = string.Format(App.GetString("Update_Downloading"), v);
            });
            var file = await Novara.Services.UpdateService.DownloadAsync(_latestRelease, progress, _updateDownloadCts.Token, _latestRelease.Sha256);
            _updateDownloading = false;



            UpdateCancelButton.IsEnabled = false;
            UpdateStatusText.Text = App.GetString("Update_Verifying");
            var actual = await System.Threading.Tasks.Task.Run(() => Novara.Services.UpdateService.Sha256Hex(file));
            var expected = _latestRelease.Sha256?.Trim();
            if (string.IsNullOrEmpty(expected) || !string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            {
                try { System.IO.File.Delete(file); } catch { }
                App.ShowToast(App.GetString("Update_Fail_Hash"), ToastTone.Error);
                ResetUpdateInstallUi();
                return;
            }
            UpdateStatusText.Text = App.GetString("Update_Launching");
            await System.Threading.Tasks.Task.Delay(400);



            if (App.Store != null && !App.Store.SaveSync())
            {
                ResetUpdateInstallUi();
                return;
            }
            try
            {
                Novara.Services.UpdateService.LaunchInstaller(file, _latestRelease.Sha256);
            }
            catch (Exception launchEx)
            {

                App.ShowToast(string.Format(App.GetString("Update_Fail_Launch"), launchEx.Message), ToastTone.Error);
                ResetUpdateInstallUi();
                return;
            }
            App.MainWindow?.BeginUpdateExit();
            App.MainWindow?.Close();
        }
        catch (OperationCanceledException)
        {
            ResetUpdateInstallUi();
        }
        catch (Exception ex)
        {
            App.ShowToast(string.Format(App.GetString("Update_Fail_Download"), ex.Message), ToastTone.Error);
            ResetUpdateInstallUi();
        }
        finally
        {
            _updateDownloadCts?.Dispose();
            _updateDownloadCts = null;
            _updateDownloading = false;
            _updateBusy = false;
        }
    }

    private void UpdateCancel_Click(object sender, RoutedEventArgs e) => CancelUpdateInteraction();

    private void CancelUpdateInteraction()
    {
        if (_updateBusy && _updateDownloading) { _updateDownloadCts?.Cancel(); return; }


        if (_updateBusy) return;
        HideUpdateDialog();
    }

    private void UpdateDialogScrim_Tapped(object sender, TappedRoutedEventArgs e) => UpdateCancel_Click(sender, e);
    private void UpdateDialogClose_Click(object sender, RoutedEventArgs e) => UpdateCancel_Click(sender, e);
    private void UpdateUpToDateScrim_Tapped(object sender, TappedRoutedEventArgs e) => HideUpdateUpToDateDialog();
    private void UpdateUpToDateClose_Click(object sender, RoutedEventArgs e) => HideUpdateUpToDateDialog();
    private void HideUpdateDialog()
    {


        var rel = _latestRelease;
        if (App.Store is { IsLoaded: true } store && rel is not null)
        {
            store.Database.AppSettings.UpdatePendingVersion = rel.Version;
            _ = store.SaveAsync();
        }
        HideOverlay(UpdateDialogOverlay, UpdateDialog, UpdateDialogTransform, () => { });
        RefreshUpdateDot();
    }



    private void RefreshUpdateDot()
    {
        var db = App.Store?.Database;
        if (db == null) return;
        var pending = db.AppSettings.UpdatePendingVersion;



        bool shouldClear;
        try
        {

            shouldClear = !string.IsNullOrEmpty(pending)
                && Novara.Services.UpdatePolicy.IsWellFormedVersion(pending)
                && !Novara.Services.UpdateService.IsNewer(pending, Novara.Services.UpdateService.CurrentVersion);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("RefreshUpdateDot: " + ex.Message);
            Novara.Services.CrashLogger.LogNote("SettingsPage.RefreshUpdateDot", ex.Message);
            shouldClear = false;
        }
        if (shouldClear)
        {
            db.AppSettings.UpdatePendingVersion = "";
            _ = App.Store!.SaveAsync();
            pending = "";
        }
        UpdateAttentionDot.Visibility = string.IsNullOrEmpty(pending) ? Visibility.Collapsed : Visibility.Visible;
    }


    public void NotifyPendingVersionChanged() => RefreshUpdateDot();
    private void HideUpdateUpToDateDialog() => HideOverlay(UpdateUpToDateOverlay, UpdateUpToDateDialog, UpdateUpToDateDialogTransform, () => { });

    private void ResetUpdateInstallUi()
    {
        UpdateProgressBar.Visibility = Visibility.Collapsed;
        UpdateStatusText.Visibility = Visibility.Collapsed;
        UpdateCancelText.Text = App.GetString("Update_Btn_Cancel");
        UpdateCancelButton.IsEnabled = true;
        UpdateInstallButton.IsEnabled = true;
        UpdateInstallText.Text = App.GetString("Update_Btn_Install");
    }



    public void ConsumeQueuedUpdate()
    {
        var rel = PendingAutoUpdateRelease;
        if (rel == null) return;


        if (_updateBusy)
        {
            App.ShowToast(App.GetString("Update_Busy_Retry"), ToastTone.Error);
            return;
        }
        PendingAutoUpdateRelease = null;
        _latestRelease = rel;

        UpdateNewTitleText.Text = string.Format(App.GetString("Update_New_Title"), Novara.Services.UpdatePolicy.FormatDisplayVersion(rel.Version));
        UpdateNewDateText.Text = string.IsNullOrEmpty(rel.Date) ? "" : string.Format(App.GetString("Update_New_Date"), rel.Date);
        var lang = App.CurrentLanguage;
        var notes = (lang == "zh-CN" || lang == "zh-TW")
            ? (rel.NotesZh ?? rel.NotesEn)
            : (rel.NotesEn ?? rel.NotesZh);
        UpdateNotesText.Text = notes ?? "";
        ResetUpdateInstallUi();
        RegisterDialogClamp(UpdateDialogOverlay, UpdateDialog);
        ShowOverlay(UpdateDialogOverlay, UpdateDialog, UpdateDialogTransform);
        _dialogScrollFit.Fit(UpdateNotesScroll, 250, SettingsRoot.ActualHeight);
        StartUpdateDownload();
    }






    private void UpdateAutoCheckCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (_suppressAutoCheckEvent) return;
        var store = App.Store;
        if (store is not { IsLoaded: true })
        {
            SyncAutoCheckCheckBoxToSetting();
            return;
        }
        bool on = UpdateAutoCheckCheckBox.IsChecked == true;
        var db = store.Database.AppSettings;
        if (db.AutoCheckUpdates == on) return;
        db.AutoCheckUpdates = on;
        if (!store.SaveSync())
        {
            db.AutoCheckUpdates = !on;
            SyncAutoCheckCheckBoxToSetting();
            App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
            return;
        }
        Services.UpdateAutoCheckService.SyncAutoCheckTimer();


        if (on) Services.UpdateAutoCheckService.NotifyManualCheckSucceeded();
    }

    private void SyncAutoCheckCheckBoxToSetting()
    {
        _suppressAutoCheckEvent = true;
        UpdateAutoCheckCheckBox.IsChecked = App.Store is { IsLoaded: true } s && s.Database.AppSettings.AutoCheckUpdates;
        _suppressAutoCheckEvent = false;
    }


}

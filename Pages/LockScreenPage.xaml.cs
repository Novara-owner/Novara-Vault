using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.System;
using Windows.UI;
using Windows.Security.Credentials.UI;
using Novara.Services;

namespace Novara.Pages;

public sealed partial class LockScreenPage : Page
{

    private const int MaxFailCount = 5;

    private static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(30);

    private static readonly Thickness StateBorderThickness = new(2);

    private bool _verifying;
    private int _failCount;
    private DispatcherTimer? _lockTimer;

    public event Action? UnlockSucceeded;




    public event Action? SealDirectUnlocked;

    public event Action? CorruptDetected;
    public event Action? IoErrorDetected;

    public LockScreenPage()
    {
        InitializeComponent();
        App.ApplyAutomationNames(this);


        if (App.CurrentLanguage == "en-US")
        {
            LockTitle.FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Assets/Fonts/Comfortaa.ttf#Comfortaa");
            LockTitle.CharacterSpacing = 0;
        }
        Novara.Services.DialogDepth.AttachContainer((Grid)Content);


        Novara.Services.DialogDepth.AttachContainer(UnlockView);



        Novara.Services.DialogDepth.AttachPair(ForgotScrim, ForgotDialog, driveChrome: false);
        LockRoot.SizeChanged += (_, _) => ReclampVisibleDialogs();
        KeyDown += Page_KeyDown;
        Unloaded += (_, _) =>
        {
            _lockTimer?.Stop(); _lockTimer = null; _autoUnlockCts?.Cancel();

            ForgotCd.Reset();
            _forgotAnimating = false;


            WindowsHelloBreathing.Stop();
            ForgotHintBreathing.Stop();
            CountdownBreathing.Stop();
        };
        Loaded += (_, _) =>
        {
            _failCount = PasswordService.GetFailCount();




            WindowsHelloText.Visibility = WindowsHelloService.IsEnabled() ? Visibility.Visible : Visibility.Collapsed;

            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(WindowsHelloText, App.GetString("Lock_WinHello_Button"));
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(ForgotPasswordText, App.GetString("Lock_Forgot_Hint"));

            if (PasswordService.IsLockoutEnabled() && PasswordService.IsLockedOut(out _))
            {
                EnterLockedState();
                return;
            }


            _failCount = PasswordService.GetFailCount();
            LockEntryAnimation.Completed -= OnLockEntryCompleted;
            LockEntryAnimation.Completed += OnLockEntryCompleted;
            LockEntryAnimation.Begin();





            DispatcherQueue.TryEnqueue(FocusPasswordInput);


            if (WindowsHelloService.IsEnabled())
            {


                _autoUnlockCts?.Cancel();
                _autoUnlockCts = new CancellationTokenSource();
                _ = AutoUnlockWithWindowsHelloAsync(_autoUnlockCts.Token);
            }
        };
    }

    private void PasswordInput_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter) { e.Handled = true; _ = VerifyAsync(); }
    }











    private CancellationTokenSource? _autoUnlockCts;






    private string? _lastLoadPw;
    private System.Threading.Tasks.Task<LoadResult?>? _lastLoadTask;



    private int _loadGeneration;
    private int _loadConsumers;

    private void PasswordInput_PasswordChanged(object sender, RoutedEventArgs e)
    {


    }





    private (System.Threading.Tasks.Task<LoadResult?> Task, int Generation) RunStoreLoadAsync(string pw)
    {
        if (_lastLoadTask is { IsCompleted: false } && _lastLoadPw == pw)
        {
            _loadConsumers++;
            return (_lastLoadTask, _loadGeneration);
        }
        _lastLoadPw = pw;
        _loadGeneration++;
        _loadConsumers = 1;
        _lastLoadTask = System.Threading.Tasks.Task.Run(() => App.Store?.LoadWithPassword(pw));
        return (_lastLoadTask, _loadGeneration);
    }










    private void RelockIfLoadIsOrphaned(int generation)
    {
        if (generation == _loadGeneration && _loadConsumers > 0) _loadConsumers--;








        if (_loadConsumers > 0) return;



        if (App.Store is { IsLoaded: true } && (!_verifying || _directUnlocked) && (!_unlockStarted || _directUnlocked)
            && (_lastLoadTask is null || _lastLoadTask.IsCompleted))
        {
            App.RelockStore();


            App.MainWindow?.BindStoreSaveFailed();
            _lastLoadTask = null;
            _lastLoadPw = null;
        }
    }

    private void UnlockButton_Click(object sender, RoutedEventArgs e) => _ = VerifyAsync();

    private bool _unlockStarted;
    private bool _directUnlocked;

    private async System.Threading.Tasks.Task VerifyAsync()
    {
        if (_verifying) return;
        if (App.MainWindow is { IsStoreDialogUp: true }) return;
        _verifying = true;
        FocusSink.Focus(FocusState.Programmatic);
        try { await UnlockWithPasswordAsync(PasswordInput.Password); }
        catch (Exception ex)
        {



            _verifying = false;
            Novara.Services.CrashLogger.LogNote("LockScreenVerify", ex.Message);
            ClearInput();
            RelockIfLoadIsOrphaned(_loadGeneration);
            App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
        }
    }





    private async void WindowsHello_Click(object sender, RoutedEventArgs e)
    {
        await TryUnlockWithWindowsHelloAsync();
    }


    private async System.Threading.Tasks.Task TryUnlockWithWindowsHelloAsync(System.Threading.CancellationToken ct = default)
    {
        if (_verifying) return;
        if (App.MainWindow is { IsStoreDialogUp: true }) return;
        _verifying = true;
        FocusSink.Focus(FocusState.Programmatic);
        try
        {
            ct.ThrowIfCancellationRequested();
            var result = await WindowsHelloService.RequestVerificationAsync(App.GetString("Lock_WinHello_VerifyMsg"));


            if (IsHelloUnavailable(result))
            {
                RetireWindowsHelloEntrance();
            }
            if (result != UserConsentVerificationResult.Verified)
            {


                if (result != UserConsentVerificationResult.Canceled)
                    await ShakeAndFlashAsync();
                _verifying = false;



                RelockIfLoadIsOrphaned(_loadGeneration);
                return;
            }

            var pw = WindowsHelloService.TryGetPassword();
            if (string.IsNullOrEmpty(pw))
            {

                RetireWindowsHelloEntrance();
                await ShakeAndFlashAsync();
                _verifying = false;
                RelockIfLoadIsOrphaned(_loadGeneration);
                return;
            }

            await UnlockWithPasswordAsync(pw, fromHello: true);
        }
        catch { _verifying = false; RelockIfLoadIsOrphaned(_loadGeneration); }
    }

    private async System.Threading.Tasks.Task AutoUnlockWithWindowsHelloAsync(System.Threading.CancellationToken ct)
    {
        try { await System.Threading.Tasks.Task.Delay(1000, ct); } catch (System.OperationCanceledException) { return; }
        if (ct.IsCancellationRequested) return;

        if (!await WindowsHelloService.IsAvailableAsync())
        {
            RetireWindowsHelloEntrance();
            return;
        }
        if (_verifying) return;
        if (LockedView.Visibility == Visibility.Visible) return;
        if (!string.IsNullOrEmpty(PasswordInput.Password)) return;
        await TryUnlockWithWindowsHelloAsync(ct);
    }




    private static bool IsHelloUnavailable(UserConsentVerificationResult result)
        => result == UserConsentVerificationResult.DeviceNotPresent
        || result == UserConsentVerificationResult.NotConfiguredForUser
        || result == UserConsentVerificationResult.DisabledByPolicy;


    private void RetireWindowsHelloEntrance()
    {
        WindowsHelloText.Visibility = Visibility.Collapsed;
        try { WindowsHelloBreathing.Stop(); } catch { }
    }

    private async System.Threading.Tasks.Task UnlockWithPasswordAsync(string pw, bool fromHello = false)
    {




        if (pw.Length == 0)
        {
            await ShakeAndFlashAsync();
            ClearInput();
            _verifying = false;
            return;
        }



        var (loadTask, generation) = RunStoreLoadAsync(pw);
        var result = await loadTask;
        if (result != null && result.Status == LoadStatus.Ok)
        {
            _failCount = 0;
            PasswordService.SetFailCount(0);
            App.ApplyStoredSettings();
            PlayExitAnimation();
            return;
        }

        if (result != null && result.Status == LoadStatus.Corrupted)
        {
            _verifying = false;
            RelockIfLoadIsOrphaned(generation);
            CorruptDetected?.Invoke();
            return;
        }
        if (result != null && result.Status == LoadStatus.IoError)
        {
            _verifying = false;
            RelockIfLoadIsOrphaned(generation);
            IoErrorDetected?.Invoke();
            return;
        }
        if (result != null && result.Status == LoadStatus.KdfTooExpensive)
        {
            _verifying = false;
            RelockIfLoadIsOrphaned(generation);
            App.ShowToast(App.GetString("Store_Err_KdfTooExpensive"), ToastTone.Error);
            return;
        }




        if (fromHello)
        {
            WindowsHelloService.Disable();
            WindowsHelloText.Visibility = Visibility.Collapsed;
            await ShakeAndFlashAsync();
            _verifying = false;
            RelockIfLoadIsOrphaned(generation);
            return;
        }




        if (pw.Length >= 12 && await TrySealDirectUnlockAsync(pw)) return;

        _failCount++;
        PasswordService.SetFailCount(_failCount);
        if (PasswordService.IsLockoutEnabled() && _failCount >= MaxFailCount)
        {
            PasswordService.SetLockoutUntil(DateTime.Now + LockDuration);
            EnterLockedState();
            RelockIfLoadIsOrphaned(generation);
            return;
        }

        await ShakeAndFlashAsync();
        ClearInput();
        _verifying = false;
        RelockIfLoadIsOrphaned(generation);
    }




    private async System.Threading.Tasks.Task<bool> TrySealDirectUnlockAsync(string pw)
    {
        var directUnlocked = false;
        try
        {


            _autoUnlockCts?.Cancel();



            var lockout = new Novara.Services.SealLockout(Novara.Services.SealSpacePaths.Default.Lockout);
            if (lockout.IsLocked) return false;

            var status = await System.Threading.Tasks.Task.Run(
                () => SealService.Current.UnlockAsync(pw, SealSessionMode.Direct));
            if (status != SealServiceStatus.Ok)
            {
                if (status == SealServiceStatus.WrongPassword) lockout.RegisterFailure();
                return false;
            }

            lockout.RegisterSuccess();







            var pendingLoad = _lastLoadTask;
            if (pendingLoad is { IsCompleted: false })
            {
                try { await pendingLoad; } catch {  }
            }
            if (App.Store is { IsLoaded: true })
            {
                App.RelockStore();
                App.MainWindow?.BindStoreSaveFailed();
                _lastLoadTask = null;
                _lastLoadPw = null;
            }



            _loadConsumers = 0;


            if (SealService.Current.ConsumeUnlockWeakened())
                App.ShowToast(App.GetString("Seal_Unlock_Weakened"));

            directUnlocked = true;
            _directUnlocked = true;
            PlayExitAnimation();
            return true;
        }
        catch (Exception ex)
        {



            Novara.Services.CrashLogger.LogNote("SealDirectUnlock", ex.Message);
            return false;
        }
        finally
        {



            if (directUnlocked && _loadConsumers > 0) _loadConsumers--;
        }
    }





    private void OnLockEntryCompleted(object? sender, object e)
    {
        ForgotHintBreathing.Begin();


        WindowsHelloBreathing.Begin();
    }






private void EnterLockedState()
    {
        _verifying = false;
        _autoUnlockCts?.Cancel();
        PasswordInput.Password = "";
        LockEntryAnimation.Stop();
        ForgotHintBreathing.Stop();
        WindowsHelloBreathing.Stop();
        UnlockView.Visibility = Visibility.Collapsed;
        LockedView.Visibility = Visibility.Visible;
        UpdateLockCountdown();
        LockedViewEntry.Begin();
        CountdownBreathing.Begin();
        _lockTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _lockTimer.Tick += (_, _) => UpdateLockCountdown();
        _lockTimer.Start();
    }

    private void UpdateLockCountdown()
    {
        var remain = PasswordService.GetRemainingLockout();
        if (remain <= TimeSpan.Zero)
        {
            ExitLockedState();
            return;
        }
        LockCountdownText.Text = remain.ToString(@"hh\:mm\:ss");
    }

    private void ExitLockedState()
    {
        _lockTimer?.Stop();
        _lockTimer = null;
        CountdownBreathing.Stop();
        LockedView.Visibility = Visibility.Collapsed;
        UnlockView.Visibility = Visibility.Visible;
        _failCount = 0;
        PasswordService.ClearLockout();
        PasswordService.SetFailCount(0);
        ClearInput();



        LockEntryAnimation.Stop();
        LockEntryAnimation.Completed -= OnLockEntryCompleted;
        LockEntryAnimation.Completed += OnLockEntryCompleted;
        LockEntryAnimation.Begin();
    }

    private bool _shakeRunning;
    private async System.Threading.Tasks.Task ShakeAndFlashAsync()
    {
        if (_shakeRunning) return;
        _shakeRunning = true;
        try
        {
        var t = PasswordInputPanelTransform;


        Novara.Services.PasswordFeedback.ShowError(PasswordInput);
        PasswordInput.BorderThickness = StateBorderThickness;




        var shake = new Storyboard();
        var sx = new DoubleAnimationUsingKeyFrames();
        Storyboard.SetTarget(sx, PasswordInputPanelTransform);
        Storyboard.SetTargetProperty(sx, "X");
        foreach (var (ms, v) in new[] { (0, 0.0), (50, -8.0), (150, 7.0), (250, -5.0), (340, 3.0), (400, 0.0) })
            sx.KeyFrames.Add(new LinearDoubleKeyFrame { KeyTime = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)), Value = v });
        shake.Children.Add(sx);
        var shaken = new TaskCompletionSource();
        shake.Completed += (_, _) => shaken.TrySetResult();
        shake.Begin();
        await shaken.Task;

        for (int i = 0; i < 2; i++)
        {
            Novara.Services.PasswordFeedback.ClearError(PasswordInput);
            await System.Threading.Tasks.Task.Delay(120);
            Novara.Services.PasswordFeedback.ShowError(PasswordInput);
            await System.Threading.Tasks.Task.Delay(120);
        }

        Novara.Services.PasswordFeedback.ClearError(PasswordInput);
        PasswordInput.BorderThickness = new Thickness(1);
        t.X = 0;
        }
        finally { _shakeRunning = false; }
    }

    private void PlayExitAnimation()
    {
        if (_unlockStarted) return;
        _unlockStarted = true;
        ForgotHintBreathing.Stop();
        WindowsHelloBreathing.Stop();
        var sb = new Storyboard();

        var tx = new DoubleAnimation { To = -240, Duration = TimeSpan.FromMilliseconds(500), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
        Storyboard.SetTarget(tx, LockTitleTransform); Storyboard.SetTargetProperty(tx, "X"); sb.Children.Add(tx);
        var to = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(500) };
        Storyboard.SetTarget(to, LockTitle); Storyboard.SetTargetProperty(to, "Opacity"); sb.Children.Add(to);

        var bx = new DoubleAnimation { To = 240, Duration = TimeSpan.FromMilliseconds(500), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
        Storyboard.SetTarget(bx, PasswordInputPanelTransform); Storyboard.SetTargetProperty(bx, "X"); sb.Children.Add(bx);
        var bo = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(500) };
        Storyboard.SetTarget(bo, PasswordInputPanel); Storyboard.SetTargetProperty(bo, "Opacity"); sb.Children.Add(bo);

        var fy = new DoubleAnimation { To = 60, Duration = TimeSpan.FromMilliseconds(500), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
        Storyboard.SetTarget(fy, ForgotTransform); Storyboard.SetTargetProperty(fy, "Y"); sb.Children.Add(fy);
        var fo = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(500) };
        Storyboard.SetTarget(fo, ForgotPasswordText); Storyboard.SetTargetProperty(fo, "Opacity"); sb.Children.Add(fo);


        var wx = new DoubleAnimation { To = -240, Duration = TimeSpan.FromMilliseconds(500), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
        Storyboard.SetTarget(wx, WindowsHelloTextTransform); Storyboard.SetTargetProperty(wx, "X"); sb.Children.Add(wx);
        var wo = new DoubleAnimation { To = 0, Duration = TimeSpan.FromMilliseconds(500) };
        Storyboard.SetTarget(wo, WindowsHelloText); Storyboard.SetTargetProperty(wo, "Opacity"); sb.Children.Add(wo);

        sb.Completed += (_, _) =>
        {
            if (_directUnlocked) SealDirectUnlocked?.Invoke();
            else UnlockSucceeded?.Invoke();
        };
        sb.Begin();
    }

    public void ClearInput()
    {
        PasswordInput.Password = string.Empty;
        if (LockedView.Visibility == Visibility.Visible) return;


        if (ForgotOverlay.Visibility == Visibility.Visible) return;
        PasswordInput.Focus(FocusState.Programmatic);
    }








    public void FocusPasswordInput()
    {
        if (LockedView.Visibility == Visibility.Visible) return;
        if (ForgotOverlay.Visibility == Visibility.Visible) return;
        PasswordInput.Focus(FocusState.Programmatic);
    }

    private void Page_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Escape) return;
        if (ForgotOverlay.Visibility == Visibility.Visible) { HideForgotDialog(); e.Handled = true; }
    }




    private void ForgotPassword_Click(object sender, RoutedEventArgs e)
    {
        ShowForgotDialog();
    }

    private bool _forgotAnimating;
    private bool _forgotCdReady;
    private bool _forgotConfirming;

    private readonly System.Collections.Generic.Dictionary<Grid, int> _dialogGens = new();
    private readonly System.Collections.Generic.Dictionary<Grid, Border> _dialogMap = new();
    private readonly DialogUi.DialogWidthFit _dialogWidthFit = new();

    private void ShowForgotDialog()
    {
        if (_forgotAnimating) return;
        _forgotConfirming = false;
        ForgotDangerIcon.Data = App.CreateGeometry(IconData.Danger);

        DialogUi.ShowOverlay(LockRoot, _dialogGens, _dialogMap, ForgotOverlay, ForgotDialog, ForgotDialogTransform, _dialogWidthFit);


        _forgotCdReady = false;
        ForgotPhraseBox.Text = "";
        ForgotConfirmButton.IsEnabled = false;
        ForgotConfirmButton.Opacity = Motion.CooldownDisabledOpacity;
        ForgotCd.Completed -= OnForgotCdCompleted;
        ForgotCd.Completed += OnForgotCdCompleted;
        ForgotCd.Start(Motion.CooldownSeconds);

        ForgotPhraseBox.Focus(FocusState.Programmatic);
        ForgotPhraseBox.SelectAll();
    }

    private void OnForgotCdCompleted()
    {
        ForgotCd.Completed -= OnForgotCdCompleted;
        _forgotCdReady = true;
        UpdateForgotConfirmState();
    }

    private void ForgotPhraseBox_TextChanged(object sender, TextChangedEventArgs e) => UpdateForgotConfirmState();


    private void UpdateForgotConfirmState()
    {
        var ok = _forgotCdReady
                 && Services.DestructiveConfirm.Matches(ForgotPhraseBox.Text, App.GetString("Lock_Forgot_Phrase"));
        ForgotConfirmButton.IsEnabled = ok;
        ForgotConfirmButton.Opacity = ok ? 1 : Motion.CooldownDisabledOpacity;
    }

    private void HideForgotDialog()
    {
        if (_forgotAnimating) return;
        _forgotAnimating = true;
        ForgotCd.Stop();
        var cdGen = ForgotCd.Generation;

        DialogUi.HideOverlay(LockRoot, _dialogGens, _dialogMap, ForgotOverlay, ForgotDialog, ForgotDialogTransform, () =>
        {
            ForgotCd.ResetAfterHide(cdGen);
            ForgotPhraseBox.Text = "";
            _forgotCdReady = false;
            _forgotAnimating = false;

            ForgotPasswordText.Focus(FocusState.Programmatic);
        });
    }

    private void ReclampVisibleDialogs()
        => DialogUi.ReclampVisibleDialogs(LockRoot, _dialogMap, widthFit: _dialogWidthFit);

    private void ForgotClose_Click(object sender, RoutedEventArgs e) => HideForgotDialog();
    private void ForgotCancel_Click(object sender, RoutedEventArgs e) => HideForgotDialog();

    private void ForgotScrim_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, ForgotScrim)) HideForgotDialog();
    }

    private void ForgotConfirm_Click(object sender, RoutedEventArgs e)
    {
        if (_forgotConfirming) return;
        if (_verifying) return;

        if (!_forgotCdReady || !ForgotConfirmButton.IsEnabled
            || !Services.DestructiveConfirm.Matches(ForgotPhraseBox.Text, App.GetString("Lock_Forgot_Phrase"))) return;
        _forgotConfirming = true;
        _verifying = true;
        _autoUnlockCts?.Cancel();
        try
        {




            var resetResult = App.Store?.ResetDatabase();
            if (resetResult == null || resetResult.Status != LoadStatus.EmptyCreated)
            {
                HideForgotDialog();
                _ = ShakeAndFlashAsync();
                return;
            }
            PasswordService.Delete();
            PasswordService.DeleteLockout();
            WindowsHelloService.Disable();
            Services.StickySync.ClearAllNotes();





            var (snapshotsDeleted, snapshotsFailed) = Services.AutoBackupService.ClearAll();
            Services.SyncService.MarkRestorePendingConfirmOrWarn("forgot-password wipe");
            if (snapshotsFailed > 0)
            {

                Services.CrashLogger.LogNote("ForgotWipe", $"snapshot clear incomplete: deleted={snapshotsDeleted} failed={snapshotsFailed}");
                App.ShowToast(App.GetString("Common_Toast_Failed"), ToastTone.Error);
            }
            HideForgotDialog();
            PlayExitAnimation();
        }
        finally { _verifying = false; }
    }
}

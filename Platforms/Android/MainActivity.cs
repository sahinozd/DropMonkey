using Android.Content;
using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Window;
using Microsoft.Xna.Framework;
using AppResources = _Microsoft.Android.Resource.Designer.ResourceConstant;

namespace DropMonkey.Android;

[Activity(
    Label = "@string/app_name",
    MainLauncher = true,
    Icon = "@drawable/icon",
    Theme = "@style/Theme.Splash",
    AlwaysRetainTaskState = true,
    LaunchMode = LaunchMode.SingleInstance,
    ScreenOrientation = ScreenOrientation.Portrait,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden
)]
public class MainActivity : AndroidGameActivity
{
    private Game1 _game;
    private View _view;
    private BackCallback _backCallback;

    protected override void OnCreate(Bundle bundle)
    {
        SetTheme(AppResources.Style.MainTheme);
        base.OnCreate(bundle);

        _game = new Game1();
        _game.OpenUrl = url => StartActivity(new Intent(Intent.ActionView, global::Android.Net.Uri.Parse(url)));
        Vibrator vibrator = GetVibrator();
        if (vibrator?.HasVibrator == true)
        {
            _game.Vibrate = milliseconds => Buzz(vibrator, milliseconds);
        }

        _view = _game.Services.GetService(typeof(View)) as View;

        SetContentView(_view);
        HideSystemBars();
        if (System.OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            _backCallback = new BackCallback(_game);
            OnBackInvokedDispatcher.RegisterOnBackInvokedCallback(0, _backCallback);
        }
        _game.Run();
    }

    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);
        if (hasFocus)
        {
            HideSystemBars();
        }
    }

    /// <summary>
    /// Plays edge to edge: hides the status and navigation bars (a swipe from the edge shows
    /// them for a moment) and draws behind the camera cutout, keeping the score below it.
    /// </summary>
    private void HideSystemBars()
    {
        Window window = Window!;
        if (System.OperatingSystem.IsAndroidVersionAtLeast(28))
        {
            WindowManagerLayoutParams attributes = window.Attributes!;
            attributes.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.ShortEdges;
            window.Attributes = attributes;
        }

        if (System.OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            if (!System.OperatingSystem.IsAndroidVersionAtLeast(35))
            {
                // From Android 15 every window is edge to edge.
                window.SetDecorFitsSystemWindows(false);
            }

            IWindowInsetsController controller = window.InsetsController!;
            controller.Hide(WindowInsets.Type.SystemBars());
            controller.SystemBarsBehavior = (int)WindowInsetsControllerBehavior.ShowTransientBarsBySwipe;
        }
        else
        {
#pragma warning disable CA1422 // The replacement above needs Android 11.
            window.DecorView.SystemUiFlags = (SystemUiFlags.ImmersiveSticky | SystemUiFlags.Fullscreen |
                SystemUiFlags.HideNavigation | SystemUiFlags.LayoutStable | SystemUiFlags.LayoutFullscreen | SystemUiFlags.LayoutHideNavigation);
#pragma warning restore CA1422
        }

        if (System.OperatingSystem.IsAndroidVersionAtLeast(28) && window.DecorView.RootWindowInsets?.DisplayCutout is DisplayCutout cutout)
        {
            _game.SafeTop = cutout.SafeInsetTop;
        }
    }

    /// <summary>The phone's vibrator, from VibratorManager on Android 12 and later.</summary>
    private Vibrator GetVibrator()
    {
        if (System.OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            return (GetSystemService(VibratorManagerService) as VibratorManager)?.DefaultVibrator;
        }

#pragma warning disable CA1422 // The replacement above needs Android 12.
        return GetSystemService(VibratorService) as Vibrator;
#pragma warning restore CA1422
    }

    /// <summary>A short buzz for crashes, power-ups and close calls. Errors are ignored: haptics are a nicety.</summary>
    private static void Buzz(Vibrator vibrator, int milliseconds)
    {
        try
        {
            if (System.OperatingSystem.IsAndroidVersionAtLeast(26))
            {
                vibrator.Vibrate(VibrationEffect.CreateOneShot(milliseconds, VibrationEffect.DefaultAmplitude));
            }
            else
            {
#pragma warning disable CA1422 // The replacement above needs Android 8.
                vibrator.Vibrate(milliseconds);
#pragma warning restore CA1422
            }
        }
        catch (Java.Lang.Exception)
        {
        }
    }

    /// <summary>
    /// Queues Android Back navigation so the game can handle it on its update thread.
    /// </summary>
    public override void OnBackPressed() => _game?.RequestBackNavigation();

    protected override void OnDestroy()
    {
        if (System.OperatingSystem.IsAndroidVersionAtLeast(33) && _backCallback != null)
        {
            OnBackInvokedDispatcher.UnregisterOnBackInvokedCallback(_backCallback);
            _backCallback.Dispose();
            _backCallback = null;
        }
        base.OnDestroy();
    }

    private sealed class BackCallback : Java.Lang.Object, IOnBackInvokedCallback
    {
        private readonly Game1 _game;
        /// <summary>
        /// Connects the native Android Back callback to the running game.
        /// </summary>
        /// <param name="game">The running game that owns the services and navigation state.</param>
        public BackCallback(Game1 game) => _game = game;
        /// <summary>
        /// Passes predictive Android Back navigation to the game.
        /// </summary>
        public void OnBackInvoked() => _game.RequestBackNavigation();
    }
}

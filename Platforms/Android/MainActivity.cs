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
        _view = _game.Services.GetService(typeof(View)) as View;

        SetContentView(_view);
        if (System.OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            _backCallback = new BackCallback(_game);
            OnBackInvokedDispatcher.RegisterOnBackInvokedCallback(0, _backCallback);
        }
        _game.Run();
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

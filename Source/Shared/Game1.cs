using System.Reflection;

using DropMonkey.Gameplay;
using DropMonkey.Graphics;
using DropMonkey.Input;
using DropMonkey.Services;

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace DropMonkey;

/// <summary>The screens the game moves between.</summary>
public enum Screen { Menu, Ready, Playing, Paused, Crashed, GameOver, Scores, About, Skins, HowTo, Stats }

/// <summary>Drop Monkey: steer a falling monkey through the gaps and grab bananas on the way down.</summary>
public sealed class Game1 : Game
{
    public const string Author = "Sahin Ozdemir";
    public const string Copyright = "© 2014-2026 Sahin Ozdemir";
    public const string GitHubUrl = "https://github.com/sahinozd/DropMonkey";
    public const string KofiUrl = "https://ko-fi.com/sahinozd";

    private const int W = (int)DropRun.Width;
    private const int H = (int)DropRun.Height;
    private const float C = W / 2f;

    // Layout, on the 768x1280 screen of the original game.
    private static readonly Rectangle PlayButton = new(40, 740, 330, 170);
    private static readonly Rectangle ScoresButton = new(398, 740, 330, 170);
    private static readonly Rectangle DailyButton = new(40, 930, 330, 115);
    private static readonly Rectangle HowToButton = new(398, 930, 330, 115);
    private static readonly Rectangle PrevButton = new(50, 1110, 160, 130);
    private static readonly Rectangle NextButton = new(558, 1110, 160, 130);
    private static readonly Rectangle SkinsButton = new(40, 1065, 210, 105);
    private static readonly Rectangle StatsButton = new(279, 1065, 210, 105);
    private static readonly Rectangle AboutButton = new(518, 1065, 210, 105);
    private static readonly Rectangle SoundButton = new(550, 440, 170, 130);
    private static readonly Rectangle VibrateButton = new(550, 590, 170, 110);
    private static readonly Rectangle AllTimeTab = new(50, 290, 324, 90);
    private static readonly Rectangle TodayTab = new(394, 290, 324, 90);
    private static readonly Rectangle SkinsPanel = new(50, 260, 668, 780);
    private static readonly Rectangle AgainButton = new(50, 890, 668, 130);
    private static readonly Rectangle MenuLeftButton = new(50, 1060, 320, 130);
    private static readonly Rectangle ScoresRightButton = new(398, 1060, 320, 130);
    private static readonly Rectangle BackButton = new(234, 1110, 300, 130);
    private static readonly Rectangle GitHubButton = new(50, 960, 320, 120);
    private static readonly Rectangle KofiButton = new(398, 960, 320, 120);
    private static readonly Rectangle NameBox = new(110, 520, 548, 110);
    private static readonly Rectangle NameOkButton = new(234, 700, 300, 100);
    private static readonly Rectangle NameLine = new(50, 1010, 668, 70);

    private readonly PointerInput _input = new();
    private readonly ScoreboardClient _scoreboard = new();
    private readonly List<(string Text, Vector2 At, Color Color, float Life)> _popups = [];
    private readonly Vector2[] _trail = new Vector2[4];
    private SpriteBatch _sb = null!;
    private RenderTarget2D _target = null!;
    private Art _art = null!;
    private Scenery _scenery = null!;
    private GameSound _sound = null!;
    private SaveData _save = null!;
    private DropRun _run = new(1);
    private Rectangle _viewport;
    private int _h = H;
    private Vector2 _shakeOffset;
    private float _time;
    private float _stateTime;
    private float _shake;
    private float _flash;
    private readonly Queue<Toast> _toasts = new();
    private Toast? _toast;
    private float _toastTime;
    private float _comboLost;
    private float _gold;
    private int _page;
    private List<MissionRow> _missionRows = [];
    private const int HowToPages = 5;
    private static readonly string[] ZoneNames = ["BRICK SKY", "JUNGLE", "ICE PEAKS", "GOLDEN NIGHT"];
    private static readonly string[] PowerNames = ["SHIELD", "MAGNET", "SLOW MOTION", "TINY MONKEY", "BANANA FRENZY"];
    private static readonly string[] PowerHelp =
        ["SMASHES ONE FLOOR OR HAZARD", "PULLS NEARBY BANANAS TO YOU", "SLOWS THE FALL FOR A WHILE", "SHRINKS YOU FOR NARROW GAPS", "LINES OF BONUS BANANAS"];
    private static readonly Color[] PowerColors = Art.PowerTints;
    private static readonly float[] PowerSeconds = [1, DropRun.MagnetSeconds, DropRun.SlowSeconds, DropRun.TinySeconds, DropRun.RainSeconds];
    private readonly Random _missionRandom = new();
    private bool _daily;
    private string _dailyDay = "";
    private bool _newDailyBest;
    private bool _bestAnnounced;
    private bool _depthAnnounced;
    private int _missionPaid;
    private float _dragY;
    private float _zoom = 1;
    private bool _scoresDaily;
    private float _fade;
    private float _scorePop;
    private int _lastScore;
    private bool _newBest;
    private bool _backRequested;
    private bool _editingName;
    private string _nameDraft = "";
    private string _globalStatus = "";
    private float _scroll;
    private Task<SubmitResult?>? _submitTask;
    private Task<ScoreList?>? _scoresTask;
    private ScoreList? _scores;

    /// <summary>Sets up a portrait window on Windows and full screen on Android.</summary>
    public Game1()
    {
        var graphics = new GraphicsDeviceManager(this) { SupportedOrientations = DisplayOrientation.Portrait };
#if ANDROID
        graphics.IsFullScreen = true;
#else
        DisplayMode display = GraphicsAdapter.DefaultAdapter.CurrentDisplayMode;
        int height = Math.Clamp(display.Height - 140, 640, H);
        graphics.PreferredBackBufferHeight = height;
        graphics.PreferredBackBufferWidth = height * W / H;
#endif
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        Window.AllowUserResizing = true;
        Window.Title = "Drop Monkey";
    }

    /// <summary>The current screen.</summary>
    public Screen Screen { get; private set; } = Screen.Menu;

    /// <summary>When set, the game writes its icons and screenshots there and exits.</summary>
    public string? ExportDirectory { get; init; }

    /// <summary>Opens a web page. The Android host replaces this with an Intent.</summary>
    public Action<string> OpenUrl { get; set; } = url =>
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception)
        {
        }
    };

    /// <summary>Buzzes the phone for the given milliseconds. The Android host sets it; on
    /// Windows it stays null and the vibration setting is hidden.</summary>
    public Action<int>? Vibrate { get; set; }

    /// <summary>The version players see, from Resources/Identity.props.</summary>
    public static string Version =>
        typeof(Game1).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "?";

    internal Art Art => _art;

    internal RenderTarget2D SceneTarget => _target;

    /// <summary>Height of the top strip the camera cutout or status bar covers, in screen pixels.
    /// The Android host sets it; the score is drawn below it.</summary>
    public float SafeTop { get; set; }

    // The screen is 768 wide and as tall as the display's shape needs: 1280 (the original 3:5
    // screen) up to 1800. The playfield keeps its bottom edge at the bottom of the screen, so
    // tall screens show more of the fall above the monkey, not more ahead. Menus stay on the
    // 768x1280 layout, centered.
    private float Lift => _h - H;

    private float MenuY => Lift / 2;

    private float HudTop => SafeTop * W / Math.Max(1, _viewport.Width);

    /// <summary>Asks the game to go back one screen, from the Android Back button.</summary>
    public void RequestBackNavigation() => _backRequested = true;

    /// <summary>Keeps letters, digits, spaces, dashes and underscores, up to 16 characters.</summary>
    /// <param name="name">Typed name.</param>
    /// <returns>The cleaned name.</returns>
    public static string Sanitize(string name) =>
        new string(name.Where(ch => char.IsAsciiLetterOrDigit(ch) || ch is ' ' or '-' or '_').Take(16).ToArray()).TrimStart();

    protected override void LoadContent()
    {
        _sb = new SpriteBatch(GraphicsDevice);
        _target = new RenderTarget2D(GraphicsDevice, W, H);
        _art = new Art(GraphicsDevice, Content);
        _scenery = new Scenery();
        _sound = new GameSound(Content);
        _save = SaveStore.Load();
        _sound.On = _save.SoundOn;
        Progress.FillMissions(_save, _missionRandom);
        if (!Progress.Unlocked(_save, _save.Skin))
        {
            _save.Skin = 0;
        }

        _art.Skin = _save.Skin;
#if !ANDROID
        Window.TextInput += (_, e) => OnText(e.Character, e.Key);
#endif
    }

    protected override void Update(GameTime gameTime)
    {
        float dt = Math.Min((float)gameTime.ElapsedGameTime.TotalSeconds, 1 / 20f);
        _time += dt;
        _stateTime += dt;
        UpdateViewport();
        _input.Update(p => ((p - _viewport.Location.ToVector2()) * W / _viewport.Width) - new Vector2(0, MenuY), IsActive);
        bool back = _backRequested || _input.KeyPressed(Keys.Escape);
        _backRequested = false;

        if (_editingName)
        {
            UpdateNameEntry(back);
        }
        else
        {
            UpdateScreen(dt, back);
        }

        for (int i = _popups.Count - 1; i >= 0; i--)
        {
            (string text, Vector2 at, Color color, float life) = _popups[i];
            _popups[i] = (text, at - new Vector2(0, 110 * dt), color, life - dt);
            if (life <= 0)
            {
                _popups.RemoveAt(i);
            }
        }

        _shake = Math.Max(0, _shake - (dt * 2.5f));
        _flash = Math.Max(0, _flash - (dt * 3));
        _comboLost = Math.Max(0, _comboLost - dt);
        float gold = _run.Fever && Screen is Screen.Playing or Screen.Paused ? 1 : 0;
        _gold += (gold - _gold) * (1 - MathF.Exp(-6 * dt));
        if (_toast != null && Screen != Screen.Paused)
        {
            _toastTime += dt;
            if (_toastTime >= _toast.Seconds)
            {
                _toast = _toasts.Count > 0 ? _toasts.Dequeue() : null;
                _toastTime = 0;
            }
        }

        _fade = Math.Max(0, _fade - (dt * 4));
        _scorePop = Math.Max(0, _scorePop - (dt * 5));
        if (_run.Score != _lastScore)
        {
            _scorePop = _run.Score > _lastScore ? 1 : 0;
            _lastScore = _run.Score;
        }

        bool inRun = Screen is Screen.Ready or Screen.Playing or Screen.Paused;
        _scenery.Depth = MathHelper.Lerp(_scenery.Depth, inRun || Screen is Screen.Crashed or Screen.GameOver ? _run.Depth : 0, dt * 2);
        float rush = Screen == Screen.Playing ? Rush : 0;
        _scenery.Rush = Screen == Screen.Playing ? 0.45f + (rush * 0.55f) : 0;

        // The faster the fall, the further the camera pulls back, up to 8%.
        float zoom = 1 - (0.08f * Math.Clamp((rush - 0.5f) / 0.9f, 0, 1));
        _zoom += (zoom - _zoom) * (1 - MathF.Exp(-3 * dt));
        float pan = Screen is Screen.Ready or Screen.Playing or Screen.Crashed ? _run.MonkeyX - (DropRun.Width / 2) : 0;
        _scenery.Pan += (pan - _scenery.Pan) * (1 - MathF.Exp(-6 * dt));
        _scenery.Update(dt, Screen switch { Screen.Playing => _run.Pace, Screen.Paused => 0, Screen.Crashed => 60, _ => 150 });
        _sound.Ambience(Screen is Screen.Ready or Screen.Playing, rush, Screen == Screen.Playing && _run.Fever, _run.FeverTime < 1.5f);
        base.Update(gameTime);
    }

    // How fast the fall feels, from 0 at the start to 1.3 in a fever at full speed (less while
    // braking): it drives the speed lines, the camera pull-back and the wind.
    private float Rush => Math.Clamp(_run.Depth + ((_run.Gear - 1) * 0.9f) + (_run.Fever ? 0.3f : 0), 0, 1.6f);

    private void Buzz(int milliseconds)
    {
        if (_save.VibrateOn)
        {
            Vibrate?.Invoke(milliseconds);
        }
    }

    private void UpdateScreen(float dt, bool back)
    {
        switch (Screen)
        {
            case Screen.Menu:
                if (back)
                {
                    Exit();
                }
                else if (_input.TappedIn(PlayButton) || _input.KeyPressed(Keys.Enter) || _input.KeyPressed(Keys.Space))
                {
                    StartRun(false);
                }
                else if (_input.TappedIn(DailyButton))
                {
                    StartRun(true);
                }
                else if (_input.TappedIn(ScoresButton))
                {
                    OpenScores(false);
                }
                else if (_input.TappedIn(HowToButton))
                {
                    _page = 0;
                    Go(Screen.HowTo);
                }
                else if (_input.TappedIn(SkinsButton))
                {
                    Go(Screen.Skins);
                }
                else if (_input.TappedIn(StatsButton))
                {
                    Go(Screen.Stats);
                }
                else if (_input.TappedIn(AboutButton))
                {
                    Go(Screen.About);
                }
                else if (_input.TappedIn(SoundButton) || _input.KeyPressed(Keys.M))
                {
                    _sound.On = _save.SoundOn = !_save.SoundOn;
                    SaveStore.Save(_save);
                }
                else if (Vibrate != null && _input.TappedIn(VibrateButton))
                {
                    _save.VibrateOn = !_save.VibrateOn;
                    SaveStore.Save(_save);
                    Buzz(40);
                }

                break;

            case Screen.Skins:
                if (back || _input.TappedIn(BackButton))
                {
                    Go(Screen.Menu);
                }

                for (int i = 0; i < Progress.Skins.Length; i++)
                {
                    if (_input.TappedIn(SkinCell(i)) && Progress.Unlocked(_save, i) && _save.Skin != i)
                    {
                        _save.Skin = _art.Skin = i;
                        SaveStore.Save(_save);
                        _sound.PowerUp();
                        _scenery.Burst(SkinCell(i).Center.ToVector2() + new Vector2(0, MenuY), Art.Yellow, 20, 420, 300);
                    }
                }

                break;

            case Screen.HowTo:
                if (back || _input.TappedIn(BackButton))
                {
                    Go(Screen.Menu);
                }
                else if ((_input.TappedIn(NextButton) || _input.KeyPressed(Keys.Right) || _input.KeyPressed(Keys.Space)) && _page < HowToPages - 1)
                {
                    _page++;
                    _stateTime = 0.3f;
                    _sound.Pass();
                }
                else if ((_input.TappedIn(PrevButton) || _input.KeyPressed(Keys.Left)) && _page > 0)
                {
                    _page--;
                    _stateTime = 0.3f;
                    _sound.Pass();
                }

                break;

            case Screen.Stats:
                if (back || _input.TappedIn(BackButton))
                {
                    Go(Screen.Menu);
                }

                break;

            case Screen.Ready:
                if (back)
                {
                    Go(Screen.Menu);
                }
                else if (_stateTime > 0.6f && (_input.Pressed || _input.KeyDown(Keys.Left) || _input.KeyDown(Keys.Right) ||
                    _input.KeyDown(Keys.A) || _input.KeyDown(Keys.D) || _input.KeyPressed(Keys.Space)))
                {
                    Go(Screen.Playing);
                }

                break;

            case Screen.Playing:
                if (back || !IsActive)
                {
                    Go(Screen.Paused);
                    break;
                }

                Steer(dt);
                _run.Update(dt);
                HandleEvents();
                CheckMilestones();
                CheckHints();
                for (int i = _trail.Length - 1; i > 0; i--)
                {
                    _trail[i] = _trail[i - 1];
                }

                _trail[0] = new Vector2(_run.MonkeyX, DropRun.MonkeyY);
                if (_run.IsOver)
                {
                    Go(Screen.Crashed);
                }

                break;

            case Screen.Paused:
                if (back)
                {
                    // Leaving a run still counts its stats and missions, not its score.
                    _missionPaid = Progress.RecordRun(_save, _run, _missionRandom);
                    SaveStore.Save(_save);
                    Go(Screen.Menu);
                }
                else if (_input.Tapped || _input.KeyPressed(Keys.Space) || _input.KeyPressed(Keys.Enter))
                {
                    Go(Screen.Playing);
                }

                break;

            case Screen.Crashed:
                if (_stateTime > 1.1f)
                {
                    FinishRun();
                }

                break;

            case Screen.GameOver:
                PollSubmit();
                if (back || _input.TappedIn(MenuLeftButton))
                {
                    Go(Screen.Menu);
                }
                else if (_input.TappedIn(AgainButton) || _input.KeyPressed(Keys.Enter) || _input.KeyPressed(Keys.Space))
                {
                    StartRun(_daily);
                }
                else if (_input.TappedIn(ScoresRightButton))
                {
                    OpenScores(_daily);
                }

                break;

            case Screen.Scores:
                if (_scoresTask is { IsCompleted: true })
                {
                    _scores = _scoresTask.Result;
                    _scoresTask = null;
                }

                if (back || _input.TappedIn(BackButton))
                {
                    Go(Screen.Menu);
                }
                else if (_input.TappedIn(_scoresDaily ? AllTimeTab : TodayTab))
                {
                    OpenScores(!_scoresDaily);
                }
                else if (_scoreboard.Enabled && _input.TappedIn(NameLine))
                {
                    BeginNameEntry();
                }

                _scroll = Math.Clamp(_scroll - (_input.Down ? _input.Delta.Y : 0) - (_input.Wheel * 50), 0, Math.Max(0, ((_scores?.Top.Count ?? 0) * 44) - 470));
                break;

            case Screen.About:
                if (back || _input.TappedIn(BackButton))
                {
                    Go(Screen.Menu);
                }
                else if (_input.TappedIn(GitHubButton))
                {
                    OpenUrl(GitHubUrl);
                }
                else if (_input.TappedIn(KofiButton))
                {
                    OpenUrl(KofiUrl);
                }

                break;
        }
    }

    private void Steer(float dt)
    {
        if (_input.Down)
        {
            _run.TargetX += _input.Delta.X * 1.3f;
        }

        float keys = (_input.KeyDown(Keys.Left) || _input.KeyDown(Keys.A) ? -1 : 0) + (_input.KeyDown(Keys.Right) || _input.KeyDown(Keys.D) ? 1 : 0);
        if (keys != 0)
        {
            _run.TargetX = _run.MonkeyX + (keys * 4400 * dt);
        }

        // Brake: slide the finger up a little from where it touched down, or hold Up/W.
        _dragY = _input.Pressed || !_input.Down ? 0 : Math.Clamp(_dragY + _input.Delta.Y, -150, 150);
        bool brake = _dragY < -70 || _input.KeyDown(Keys.Up) || _input.KeyDown(Keys.W);
        _run.Throttle = brake ? -1 : 0;
    }

    // Shows a message in the band under the score, above the monkey, so it never covers the
    // gaps ahead. Major messages (zones, fever, missions, tips) wait their turn; minor ones
    // show only when nothing major is up, and a newer one replaces them.
    private void Say(string title, Color color, bool major = false, string detail = "", float seconds = 0)
    {
        var toast = new Toast(title, detail, color, seconds > 0 ? seconds : major ? 1.8f : 1f, major);
        if (_toast is not { Major: true })
        {
            _toast = toast;
            _toastTime = 0;
        }
        else if (major && _toasts.Count < 4)
        {
            _toasts.Enqueue(toast);
        }
    }

    // A tip shown once ever, the first time the player meets something.
    private void Hint(string key, string title, string detail, Color? color = null)
    {
        if (_save.Hints.Contains(key))
        {
            return;
        }

        _save.Hints.Add(key);
        Say(title, color ?? Art.Lime, true, detail, 3);
    }

    private void CheckHints()
    {
        foreach (Floor f in _run.Floors.Where(f => !f.Passed && !f.Smashed && f.Kind != FloorKind.Plain && f.Y < DropRun.Height - 150))
        {
            (string title, string detail) = f.Kind switch
            {
                FloorKind.Moving => ("SLIDING GAP", "THE ARROW SHOWS THE WAY"),
                FloorKind.StopGo => ("STOP-AND-GO GAP", "IT SLIDES, THEN WAITS"),
                FloorKind.Closing => ("CLOSING GAP", "IT NARROWS AS YOU COME"),
                FloorKind.Bouncy => ("BOUNCY FLOOR", "IT THROWS YOU BACK UP ONCE"),
                FloorKind.TwoGap => ("TWO GAPS", "THE NARROW ONE HIDES GOLD"),
                _ => ("CRACKED PANEL", "BREAKS, BUT NO POINT, NO COMBO"),
            };
            Hint(f.Kind.ToString(), title, detail);
        }

        foreach (Hazard h in _run.Hazards.Where(h => !h.Gone))
        {
            if (h.Kind == HazardKind.Bird && h.Y < DropRun.Height - 100)
            {
                Hint("Bird", "BIRD!", "DODGE IT, OR SMASH IT IN A FEVER", Art.Red);
            }
            else if (h.Kind == HazardKind.Coconut)
            {
                Hint("Coconut", "COCONUT!", "WATCH FOR THE RED ! UP TOP", Art.Red);
            }
        }

        if (_run.Combo >= 3)
        {
            Hint("Combo", "BANANA COMBO", "10 IN A ROW: BANANA FEVER", Art.Yellow);
        }
    }

    // Missions completed mid-run, a new best score and passing the old record depth.
    private void CheckMilestones()
    {
        foreach (Mission mission in Progress.Check(_save, _run))
        {
            _sound.Mission();
            Buzz(50);
            Say("MISSION DONE!", Art.Yellow, true, $"{Progress.Describe(mission)}  +{Progress.Reward(mission.Tier)}", 2);
        }

        if (!_bestAnnounced && _save.Best > 0 && _run.Score > _save.Best)
        {
            _bestAnnounced = true;
            Say("NEW BEST!", Art.Lime, true, "", 1.2f);
            _sound.NearMiss();
        }

        if (!_depthAnnounced && _save.BestFloors > 0 && _run.FloorsPassed > _save.BestFloors)
        {
            _depthAnnounced = true;
            Say("DEEPEST FALL EVER!", Art.Yellow, true, "", 1.2f);
        }
    }

    private void HandleEvents()
    {
        // At high speed the small score popups go quiet; sounds and sparks still tell the story.
        bool quiet = Rush > 0.8f;
        foreach (RunEvent e in _run.Events)
        {
            var at = new Vector2(e.X, e.Y);
            switch (e.Kind)
            {
                case RunEventKind.FloorPassed:
                    _sound.Pass();
                    _scenery.Burst(new Vector2(e.X, DropRun.MonkeyY - 50), Color.White, 10, 260, -200);
                    _scenery.Burst(new Vector2(e.X - 90, e.Y + 30), new Color(200, 120, 60), 8, 240);
                    _scenery.Burst(new Vector2(e.X + 90, e.Y + 30), new Color(200, 120, 60), 8, 240);
                    if (_run.FloorsPassed % 10 == 0)
                    {
                        _sound.SpeedUp();
                        Say("SPEED UP!", Color.White);
                        _flash = 0.2f;
                    }

                    break;
                case RunEventKind.Banana:
                case RunEventKind.GoldenBanana:
                    bool gold = e.Kind == RunEventKind.GoldenBanana;
                    _sound.Banana(_run.Combo, gold);
                    _scenery.Burst(at, gold ? Art.Gold : Art.Yellow, gold ? 30 : 16, gold ? 520 : 380, 400);
                    if (!quiet || gold)
                    {
                        Popup($"+{e.Points}", at - new Vector2(0, 40), gold ? Art.Gold : Art.Yellow);
                    }

                    break;
                case RunEventKind.BananaMissed:
                    _comboLost = 0.9f;
                    break;
                case RunEventKind.PowerUp:
                    bool frenzy = e.Points == (int)PowerKind.Rain;
                    if (frenzy)
                    {
                        _sound.Frenzy();
                    }
                    else
                    {
                        _sound.PowerUp();
                    }

                    Buzz(frenzy ? 60 : 20);
                    _scenery.Burst(at, PowerColors[e.Points], 26, 480, 300);
                    Say(PowerNames[e.Points] + "!", PowerColors[e.Points], frenzy, frenzy ? "BANANA TRAILS AHEAD" : "", frenzy ? 1.6f : 0);
                    _flash = 0.2f;
                    break;
                case RunEventKind.ShieldBreak:
                    _sound.Smash();
                    Buzz(50);
                    _shake = 0.7f;
                    _flash = 0.3f;
                    _scenery.Burst(at + new Vector2(0, 30), new Color(200, 120, 60), 40, 700);
                    _scenery.Burst(at, e.Points == 1 ? Art.Gold : new Color(150, 210, 255), 24, 520, 200);
                    Popup("SMASH!", new Vector2(_run.MonkeyX, DropRun.MonkeyY - 120), Color.White);
                    break;
                case RunEventKind.HazardSmash:
                    _sound.Smash();
                    Buzz(50);
                    _shake = 0.5f;
                    _scenery.Burst(at, e.Points == (int)HazardKind.Bird ? new Color(80, 170, 255) : new Color(150, 90, 40), 30, 600);
                    Popup(e.Points == (int)HazardKind.Bird ? "BONK!" : "CRACK!", new Vector2(_run.MonkeyX, DropRun.MonkeyY - 120), Color.White);
                    break;
                case RunEventKind.NearMiss:
                    _sound.NearMiss();
                    Buzz(15);
                    _scenery.Burst(at, Art.Lime, 14, 360, -100);
                    if (!quiet)
                    {
                        Popup("+2", at + new Vector2(0, -110), Art.Lime);
                    }

                    break;
                case RunEventKind.Bounce:
                    _sound.Bounce();
                    Buzz(40);
                    _shake = 0.35f;
                    _scenery.Burst(at, Art.Lime, 18, 420, 600);
                    Popup("BOING!", new Vector2(_run.MonkeyX, DropRun.MonkeyY - 120), Art.Lime);
                    break;
                case RunEventKind.Crumble:
                    _sound.Crumble();
                    Buzz(40);
                    _shake = 0.4f;
                    _scenery.Burst(at + new Vector2(0, 30), new Color(150, 110, 80), 36, 560);
                    Popup("NO POINT", new Vector2(_run.MonkeyX, DropRun.MonkeyY - 120), Color.White);
                    break;
                case RunEventKind.FeverStart:
                    _sound.Fever();
                    Buzz(60);
                    _flash = 0.3f;
                    if (_save.Hints.Contains("Fever"))
                    {
                        Say("BANANA FEVER!", Art.Gold, true, "DOUBLE POINTS", 1.5f);
                    }
                    else
                    {
                        Hint("Fever", "BANANA FEVER!", "DOUBLE POINTS, SMASH EVERYTHING", Art.Gold);
                    }

                    break;
                case RunEventKind.FeverEnd:
                    Say("FEVER OVER", Color.White);
                    break;
                case RunEventKind.CoconutDrop:
                    _sound.Warning();
                    break;
                case RunEventKind.ZoneReached:
                    _sound.SpeedUp();
                    int lap = e.Points / DropRun.Zones;
                    Say($"ZONE {e.Points + 1}", Art.Lime, true, ZoneNames[e.Points % DropRun.Zones] + (lap > 0 ? $" {new string('+', Math.Min(3, lap))}" : ""), 2);
                    _flash = 0.3f;
                    break;
                case RunEventKind.Crash:
                    _sound.Crash();
                    Buzz(140);
                    _shake = 1;
                    _flash = 0.4f;
                    _scenery.Burst(at, new Color(160, 100, 40), 24, 600);
                    _scenery.Burst(at, Color.White, 12, 420);
                    break;
            }
        }
    }

    // A small number or word floating up from where something happened, above the monkey.
    private void Popup(string text, Vector2 at, Color color) => _popups.Add((text, at, color, 0.8f));

    private void StartRun(bool daily)
    {
        _daily = daily;
        _dailyDay = Progress.DailyDay(DateTime.UtcNow);
        _run = daily ? new DropRun(Progress.DailySeed(_dailyDay)) : new DropRun();
        _bestAnnounced = _depthAnnounced = false;
        _missionPaid = 0;
        _dragY = 0;
        _toasts.Clear();
        _toast = null;
        _comboLost = 0;
        _missionRows = [];
        Array.Fill(_trail, new Vector2(C, -DropRun.MaxHeight));
        _popups.Clear();
        Go(Screen.Ready);
    }

    // Today's daily best, or 0 when the player has not played today's drop yet.
    private int DailyBest => _save.DailyDay == Progress.DailyDay(DateTime.UtcNow) ? _save.DailyBest : 0;

    private void FinishRun()
    {
        _newBest = _run.Score > _save.Best;
        _newDailyBest = false;
        if (_daily)
        {
            if (_save.DailyDay != _dailyDay)
            {
                _save.DailyDay = _dailyDay;
                _save.DailyBest = 0;
            }

            _newDailyBest = _run.Score > _save.DailyBest;
            _save.DailyBest = Math.Max(_save.DailyBest, _run.Score);
        }

        if (_newBest || _newDailyBest)
        {
            _scenery.ConfettiShower();
        }

        _save.Best = Math.Max(_save.Best, _run.Score);
        _missionRows = MissionRowsBefore();
        _missionPaid = Progress.RecordRun(_save, _run, _missionRandom);
        MissionRowsAfter();
        SaveStore.Save(_save);
        _globalStatus = !_scoreboard.Enabled ? "" : _run.Score == 0 ? "SCORE A POINT TO JOIN THE WORLD BOARD" : "";
        Go(Screen.GameOver);
        if (_scoreboard.Enabled && _run.Score > 0)
        {
            if (string.IsNullOrWhiteSpace(_save.Name))
            {
                BeginNameEntry();
            }
            else
            {
                Submit();
            }
        }
    }

    // The missions as they stood at the end of the run, for the game over screen.
    private List<MissionRow> MissionRowsBefore()
    {
        Progress.Check(_save, _run);
        return [.. _save.Missions.Select(m => new MissionRow(
            Progress.Describe(m), Math.Min(Progress.Measure(m.Kind, _run), Progress.Target(m.Kind, m.Tier)),
            Progress.Target(m.Kind, m.Tier), m.Done, Progress.Reward(m.Tier), null))];
    }

    // Completed missions are replaced at the end of the list; pair each with its replacement.
    private void MissionRowsAfter()
    {
        int kept = _missionRows.Count(r => !r.Done);
        Queue<Mission> fresh = new(_save.Missions.Skip(kept));
        for (int i = 0; i < _missionRows.Count; i++)
        {
            if (_missionRows[i].Done && fresh.Count > 0)
            {
                _missionRows[i] = _missionRows[i] with { Next = Progress.Describe(fresh.Dequeue()) };
            }
        }
    }

    // A daily run goes to today's board and to the all-time board; the status shows the daily rank.
    private void Submit()
    {
        _globalStatus = "SENDING TO THE WORLD BOARD...";
        _submitTask = _scoreboard.SubmitAsync(_save.PlayerId, _save.Name, _run.Score, _run.Elapsed, _daily ? _dailyDay : null);
        if (_daily)
        {
            _ = _scoreboard.SubmitAsync(_save.PlayerId, _save.Name, _run.Score, _run.Elapsed);
        }
    }

    private void PollSubmit()
    {
        if (_submitTask is not { IsCompleted: true })
        {
            return;
        }

        SubmitResult? result = _submitTask.Result;
        _submitTask = null;
        string board = _daily ? "TODAY'S" : "WORLD";
        _globalStatus = result switch
        {
            null => "OFFLINE - SCORE KEPT ON THIS DEVICE",
            { Accepted: false } => "SCORE NOT ACCEPTED",
            { Rank: int rank } => $"{board} RANK #{rank}!",
            _ => $"NOT IN {board} TOP 100 YET",
        };
    }

    private void OpenScores(bool daily)
    {
        _scores = null;
        _scroll = 0;
        _scoresDaily = daily;
        _scoresTask = _scoreboard.Enabled ? _scoreboard.GetTopAsync(_save.PlayerId, daily) : null;
        Go(Screen.Scores);
    }

    // One cell of the 3x2 skin grid.
    private static Rectangle SkinCell(int i) =>
        new(SkinsPanel.X + 14 + (i % 3 * 214), SkinsPanel.Y + 110 + (i / 3 * 320), 212, 305);

    private void BeginNameEntry()
    {
        _editingName = true;
        _nameDraft = _save.Name;
#if ANDROID
        _ = ShowAndroidKeyboard();
#endif
    }

#if ANDROID
    private async Task ShowAndroidKeyboard()
    {
        string? typed = await KeyboardInput.Show("Your name", "Shown on the world scoreboard", _nameDraft);
        if (typed != null)
        {
            _nameDraft = Sanitize(typed);
        }
    }
#endif

    private void UpdateNameEntry(bool back)
    {
        if (back)
        {
            _editingName = false;
            return;
        }

#if ANDROID
        if (_input.TappedIn(NameBox))
        {
            _ = ShowAndroidKeyboard();
        }
#endif

        if ((_input.TappedIn(NameOkButton) || _input.KeyPressed(Keys.Enter)) && _nameDraft.Trim().Length > 0)
        {
            _save.Name = _nameDraft.Trim();
            SaveStore.Save(_save);
            _editingName = false;
            if (Screen == Screen.GameOver && _run.Score > 0)
            {
                Submit();
            }
        }
    }

    private void OnText(char c, Keys key)
    {
        if (!_editingName)
        {
            return;
        }

        _nameDraft = key == Keys.Back ? _nameDraft[..Math.Max(0, _nameDraft.Length - 1)] : Sanitize(_nameDraft + c);
    }

    private void Go(Screen screen)
    {
        if (screen is Screen.Menu or Screen.Scores or Screen.About or Screen.Ready or Screen.Skins or Screen.HowTo or Screen.Stats)
        {
            _fade = 1;
        }

        Screen = screen;
        _stateTime = 0;
    }

    /// <summary>The screen height used while exporting artwork: 1280 by default, taller for
    /// screenshots in a taller shape.</summary>
    internal int ExportHeight { get; set; } = H;

    /// <summary>Applies <see cref="ExportHeight"/> before drawing an exported screenshot.</summary>
    internal void ApplyViewport() => UpdateViewport();

    private void UpdateViewport()
    {
        Rectangle b = GraphicsDevice.PresentationParameters.Bounds;
        int height = ExportDirectory != null ? ExportHeight : b.Width <= 0 ? H : Math.Clamp((int)MathF.Round(W * b.Height / (float)b.Width), H, (int)DropRun.MaxHeight);
        if (height != _h)
        {
            _h = height;
            _target.Dispose();
            _target = new RenderTarget2D(GraphicsDevice, W, _h);
        }

        _scenery.Height = _h;
        _scenery.WorldOffset = Lift;
        float scale = Math.Min(b.Width / (float)W, b.Height / (float)_h);
        int w = (int)(W * scale), h = (int)(_h * scale);
        _viewport = new Rectangle((b.Width - w) / 2, (b.Height - h) / 2, w, h);
    }

    // Restarts the sprite batch with everything moved down by dy, plus the screen shake. A zoom
    // below 1 pulls the camera back around the monkey, for the playfield at high speed.
    private void Layer(float dy, float zoom = 1)
    {
        Matrix transform = Matrix.CreateTranslation(_shakeOffset.X, _shakeOffset.Y + dy, 0);
        if (zoom != 1)
        {
            var pivot = new Vector3(C, DropRun.MonkeyY, 0);
            transform = Matrix.CreateTranslation(-pivot) * Matrix.CreateScale(zoom, zoom, 1) * Matrix.CreateTranslation(pivot) * transform;
        }

        _sb.End();
        _sb.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: transform);
    }

    /// <summary>Sets up a screen with a simulated run, for exported screenshots.</summary>
    /// <param name="screen">Screen to show.</param>
    /// <param name="frames">Frames of autopilot play to simulate first.</param>
    internal void PrepareDemo(Screen screen, int frames)
    {
        _run = new DropRun(3);
        _save.Best = Math.Max(_save.Best, 42);
        for (int i = 0; i < frames && !_run.IsOver; i++)
        {
            Floor next = _run.Floors.First(f => f.Y + DropRun.FloorThickness > DropRun.MonkeyY - DropRun.HitHalfHeight);
            Banana? banana = _run.Bananas.FirstOrDefault(b => !b.Resolved && b.Y < next.Y);
            _run.TargetX = banana != null && next.Y - DropRun.MonkeyY > 160 ? banana.X : next.GapCenter;
            _run.Update(1 / 60f);
            _scenery.Update(1 / 60f, _run.Speed);
            Array.Copy(_trail, 0, _trail, 1, _trail.Length - 1);
            _trail[0] = new Vector2(_run.MonkeyX, DropRun.MonkeyY);
        }

        if (screen == Screen.Playing)
        {
            // Show off a shield on the monkey and a magnet bubble on the way.
            _run.PowerUps.Add(new PowerUp { X = _run.MonkeyX, Y = DropRun.MonkeyY, Kind = PowerKind.Shield });
            _run.Update(1 / 60f);
            _run.PowerUps.Add(new PowerUp { X = 560, Y = DropRun.MonkeyY + 360, Kind = PowerKind.Magnet });
        }

        // A fixed set of missions, so the screenshots look the same on every machine.
        _missionRows = [];
        foreach (Mission m in new[] { new Mission { Kind = MissionKind.Bananas }, new Mission { Kind = MissionKind.Floors, Tier = 2 }, new Mission { Kind = MissionKind.Fever } })
        {
            int need = Progress.Target(m.Kind, m.Tier), have = Math.Min(need, Progress.Measure(m.Kind, _run));
            _missionRows.Add(new MissionRow(Progress.Describe(m), have, need, have >= need, Progress.Reward(m.Tier), "MAKE 3 CLOSE CALLS"));
        }

        _missionPaid = _missionRows.Where(r => r.Done).Sum(r => r.Reward);
        _popups.Clear();
        _toasts.Clear();
        _toast = null;
        _time = 2.4f;
        _stateTime = 2;
        _newBest = screen == Screen.GameOver;
        _globalStatus = screen == Screen.GameOver ? "WORLD RANK #7!" : "";
        _scenery.Depth = screen is Screen.Menu or Screen.About ? 0 : _run.Depth;
        _scenery.Rush = screen == Screen.Playing ? 0.45f + (_run.Depth * 0.55f) : 0;
        Screen = screen;
    }

    protected override void Draw(GameTime gameTime)
    {
        if (ExportDirectory != null)
        {
            ArtworkExporter.Export(this, GraphicsDevice, _sb, ExportDirectory);
            Exit();
            return;
        }

        DrawScene();
        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(new Color(14, 40, 90));
        _sb.Begin(samplerState: SamplerState.LinearClamp);
        _sb.Draw(_target, _viewport, Color.White);
        _sb.End();
        base.Draw(gameTime);
    }

    /// <summary>Draws the current screen into the 768-wide scene target.</summary>
    internal void DrawScene()
    {
        GraphicsDevice.SetRenderTarget(_target);
        _shakeOffset = _shake > 0 ? new Vector2(MathF.Sin(_time * 90), MathF.Cos(_time * 77)) * 20 * _shake * _shake : Vector2.Zero;
        _sb.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: Matrix.CreateTranslation(_shakeOffset.X, _shakeOffset.Y, 0));
        _scenery.DrawBack(_sb, _art, _time);
        switch (Screen)
        {
            case Screen.Menu:
                Layer(MenuY);
                DrawMenu();
                break;
            case Screen.Scores:
                Layer(MenuY);
                DrawScores();
                break;
            case Screen.About:
                Layer(MenuY);
                DrawAbout();
                break;
            case Screen.Skins:
                Layer(MenuY);
                DrawSkins();
                break;
            case Screen.HowTo:
                Layer(MenuY);
                DrawHowTo();
                break;
            case Screen.Stats:
                Layer(MenuY);
                DrawStats();
                break;
            default:
                DrawPlay();
                break;
        }

        Layer(0);
        if (_editingName)
        {
            _art.Rect(_sb, 0, 0, W, _h, Color.Black * 0.6f);
            Layer(MenuY);
            DrawNameEntry();
            Layer(0);
        }

        if (_fade > 0)
        {
            _art.Rect(_sb, -40, -40, W + 80, _h + 80, new Color(14, 40, 90) * _fade);
        }

        if (_flash > 0)
        {
            _art.Rect(_sb, -40, -40, W + 80, _h + 80, Color.White * (_flash * 0.5f));
        }

        _sb.End();
    }

    // Active power-ups as small bubbles with a draining bar, top left.
    private void DrawPowerTimers()
    {
        if (Screen != Screen.Playing)
        {
            return;
        }

        var at = new Vector2(70, 90 + HudTop);
        float[] left = [_run.Shielded ? 1 : 0, _run.MagnetTime, _run.SlowTime, _run.TinyTime, _run.RainTime];
        for (int kind = 0; kind < left.Length; kind++)
        {
            if (left[kind] <= 0)
            {
                continue;
            }

            _sb.Draw(_art.Powers[kind], at, null, Color.White, 0, new Vector2(64), 0.5f, SpriteEffects.None, 0);
            _art.Rect(_sb, at.X - 32, at.Y + 38, 64, 8, Color.Black * 0.35f);
            _art.Rect(_sb, at.X - 32, at.Y + 38, 64 * (left[kind] / PowerSeconds[kind]), 8, PowerColors[kind]);
            at.X += 90;
        }

        // The brake meter, top right, while it is not full.
        if (_run.BrakeEnergy < 1)
        {
            var bar = new Vector2(W - 170, 90 + HudTop);
            _art.Text(_sb, "BRAKE", bar + new Vector2(60, -22), 3, Color.White);
            _art.Rect(_sb, bar.X, bar.Y, 120, 12, Color.Black * 0.35f);
            _art.Rect(_sb, bar.X, bar.Y, 120 * _run.BrakeEnergy, 12, _run.BrakeSpent ? Art.Red : new Color(120, 200, 255));
        }
    }

    // The fever bar under the score: it fills with the banana combo and drains during a fever.
    private void DrawFeverBar()
    {
        float y = 172 + HudTop;
        bool fever = _run.Fever;
        float pulse = 0.5f + (0.5f * MathF.Sin(_time * 14));
        Color fill = fever ? Color.Lerp(Art.Gold, Color.White, pulse * 0.6f) : Art.Yellow;
        _art.Rect(_sb, C - 150, y, 300, 20, Color.Black * 0.4f);
        _art.Rect(_sb, C - 150, y, 300 * _run.FeverCharge, 20, fill);
        _art.Text(_sb, fever ? "FEVER X2" : "FEVER", new Vector2(C, y + 10), 2.6f, fever ? Color.Lerp(Color.White, Art.Gold, pulse) : Color.White);
    }

    // The message band under the score: one message at a time, popping in and fading out.
    private void DrawToast()
    {
        if (_toast == null || Screen is not (Screen.Playing or Screen.Paused))
        {
            return;
        }

        float pop = Math.Min(1, _toastTime * 8);
        pop = 1 + (2.7f * MathF.Pow(pop - 1, 3)) + (1.7f * MathF.Pow(pop - 1, 2));
        float alpha = Math.Clamp((_toast.Seconds - _toastTime) * 4, 0, 1);
        float y = 232 + HudTop;
        float px = (_toast.Major ? 7.5f : 5.5f) * pop;
        px *= Math.Min(1, (W - 60) / Math.Max(1, _art.Measure(_toast.Title, px).X));
        _art.Text(_sb, _toast.Title, new Vector2(C, y), px, _toast.Color * alpha);
        if (_toast.Detail.Length > 0)
        {
            float dpx = Math.Min(4, 4 * (W - 40) / Math.Max(1, _art.Measure(_toast.Detail, 4).X));
            _art.Text(_sb, _toast.Detail, new Vector2(C, y + 54), dpx, Color.White * alpha);
        }
    }

    // Banana fever: a pulsing golden frame around the whole screen.
    private void DrawFeverFrame()
    {
        float ending = _run.FeverTime < 1.5f && _time % 0.3f < 0.12f ? 0.35f : 1;
        float pulse = 0.5f + (0.5f * MathF.Sin(_time * 10));
        float t = 16 + (pulse * 8);
        Color gold = Art.Gold * (0.75f * ending);
        foreach ((float k, float a) in new[] { (1f, 1f), (2.2f, 0.35f) })
        {
            float b = t * k;
            Color c = gold * a;
            _art.Rect(_sb, 0, 0, W, b, c);
            _art.Rect(_sb, 0, _h - b, W, b, c);
            _art.Rect(_sb, 0, b, b, _h - (2 * b), c);
            _art.Rect(_sb, W - b, b, b, _h - (2 * b), c);
        }
    }

    // A ring of golden dots around the monkey: the fever time left. It blinks near the end.
    private void FeverRing(Vector2 at, float left, float radius)
    {
        if (left < 0.25f && _time % 0.3f < 0.12f)
        {
            return;
        }

        const int dots = 28;
        int lit = (int)MathF.Ceiling(dots * left);
        for (int i = 0; i < lit; i++)
        {
            float a = (i * MathF.Tau / dots) - (MathF.PI / 2);
            var p = at + (new Vector2(MathF.Cos(a), MathF.Sin(a)) * radius);
            _art.Disc(_sb, p, 8, Art.Shadow * 0.6f);
            _art.Disc(_sb, p, 6, i == lit - 1 ? Color.White : Art.Gold);
        }
    }

    private void DrawPlay()
    {
        bool crashed = Screen is Screen.Crashed or Screen.GameOver;
        float monkeyY = Screen switch
        {
            Screen.Ready => MathHelper.Lerp(-120 - Lift, DropRun.MonkeyY, Math.Min(1, _stateTime / 0.6f)),
            Screen.Crashed => DropRun.MonkeyY - (MathF.Sin(Math.Min(_stateTime, 1) * MathF.PI) * 90),
            _ => DropRun.MonkeyY,
        };

        Layer(Lift, _zoom);
        foreach (Banana b in _run.Bananas.Where(b => !b.Taken))
        {
            _art.BananaSprite(_sb, new Vector2(b.X, b.Y), _time, b.Golden, b.Bonus ? 0.95f : 1.15f);
        }

        foreach (PowerUp p in _run.PowerUps.Where(p => !p.Taken))
        {
            _art.PowerUpSprite(_sb, new Vector2(p.X, p.Y), _time, (int)p.Kind);
        }

        foreach (Floor f in _run.Floors)
        {
            _art.FloorSprite(_sb, f, _time, _gold);
            if (f.Number == _save.BestFloors + 1 && _save.BestFloors > 0 && !f.Passed)
            {
                // Where the deepest fall so far ended: a ribbon just above that floor.
                float y = f.Y - 40;
                for (float x = 0; x < W; x += 48)
                {
                    _art.Rect(_sb, x, y, 28, 6, Art.Red * 0.85f);
                }

                _art.Text(_sb, $"YOUR BEST: {_save.BestFloors}", new Vector2(C, y - 22), 3, Color.White);
            }
        }

        foreach (Hazard h in _run.Hazards.Where(h => !h.Gone))
        {
            if (h.Kind == HazardKind.Bird)
            {
                _art.BirdSprite(_sb, h, _time);
            }
            else
            {
                _art.CoconutSprite(_sb, new Vector2(h.X, h.Y), _time);
                if (h.Y < -Lift + 20 && _time % 0.3f < 0.2f)
                {
                    // Still above the screen: a warning at the top edge, right above where it falls.
                    _art.Text(_sb, "!", new Vector2(h.X, -Lift + 60 + HudTop), 9, Art.Red);
                }
            }
        }

        float monkeyScale = _run.Tiny && !crashed ? 1.2f * 0.62f : 1.2f;
        if (Screen == Screen.Playing)
        {
            for (int i = _trail.Length - 1; i > 0; i--)
            {
                Color trail = _run.Fever ? Art.Gold * (0.35f / i) : Color.White * (0.1f / i);
                _sb.Draw(_art.Monkey, _trail[i] - new Vector2(0, i * 18), new Rectangle(0, 0, 240, 240), trail, 0, new Vector2(120), 0.67f * monkeyScale / 1.2f, SpriteEffects.None, 0);
            }
        }

        if (_run.MagnetTime > 0 && !crashed)
        {
            float k = Math.Min(1, _run.MagnetTime);
            _art.Halo(_sb, new Vector2(_run.MonkeyX, monkeyY), 150 + (MathF.Sin(_time * 12) * 14), new Color(255, 80, 80) * 0.3f * k);
        }

        if (_run.Fever && !crashed)
        {
            _art.Halo(_sb, new Vector2(_run.MonkeyX, monkeyY), 170 + (MathF.Sin(_time * 16) * 20), Art.Gold * 0.55f);
        }

        _art.MonkeySprite(_sb, new Vector2(_run.MonkeyX, monkeyY), crashed ? 0 : _run.Velocity, _time, monkeyScale, Screen == Screen.Crashed ? _stateTime * 9 : 0, crashed);
        if (_run.Shielded && !crashed)
        {
            _art.ShieldBubble(_sb, new Vector2(_run.MonkeyX, monkeyY), _time);
        }

        if (_run.Fever && !crashed)
        {
            FeverRing(new Vector2(_run.MonkeyX, monkeyY), _run.FeverTime / DropRun.FeverSeconds, _run.Tiny ? 80 : 110);
        }

        Layer(0);
        _scenery.DrawFront(_sb, _art);
        if (_run.SlowTime > 0)
        {
            _art.Rect(_sb, 0, 0, W, _h, new Color(120, 80, 255) * 0.14f * Math.Min(1, _run.SlowTime));
        }

        if (_run.Fever && !crashed)
        {
            _art.Rect(_sb, 0, 0, W, _h, Art.Gold * (0.05f + (0.02f * MathF.Sin(_time * 10))));
            DrawFeverFrame();
        }

        DrawPowerTimers();

        Layer(Lift);
        foreach ((string text, Vector2 at, Color color, float life) in _popups)
        {
            _art.Text(_sb, text, at, 5.5f, color * Math.Min(1, life * 3));
        }

        Layer(0);
        if (Screen is Screen.Playing or Screen.Paused or Screen.Crashed)
        {
            _art.Text(_sb, _run.Score.ToString(), new Vector2(C, 88 + HudTop), 12 * (1 + (_scorePop * 0.35f)), _run.Fever ? Art.Yellow : Color.White);
            if (_comboLost > 0 && _run.Combo <= 1)
            {
                _art.Text(_sb, "COMBO LOST", new Vector2(C, 150 + HudTop), 3.4f, new Color(255, 150, 140) * Math.Min(1, _comboLost * 3));
            }
            else if (_run.Combo > 1)
            {
                _art.Text(_sb, $"COMBO X{_run.Combo}", new Vector2(C, 150 + HudTop), 3.4f, Art.Yellow);
            }

            DrawFeverBar();
            DrawToast();
        }

        if (Screen == Screen.Paused)
        {
            _art.Rect(_sb, 0, 0, W, _h, Color.Black * 0.45f);
        }

        Layer(MenuY);
        if (Screen == Screen.Ready)
        {
            _art.Text(_sb, "GET\nREADY", new Vector2(C, 660), 15 + MathF.Sin(_time * 6), Art.Lime);
            float sway = MathF.Sin(_time * 3) * 110;
            _art.Hand(_sb, new Vector2(C + sway, 880));
            _art.Text(_sb, _daily ? $"DAILY DROP {_dailyDay}" : "DRAG TO STEER", new Vector2(C, 1080), 5, _daily ? Art.Yellow : Color.White);
#if ANDROID
            _art.Text(_sb, "SLIDE YOUR FINGER UP TO BRAKE", new Vector2(C, 1150), 3.5f, Color.White);
#else
            _art.Text(_sb, "HOLD UP / W TO BRAKE", new Vector2(C, 1150), 3.5f, Color.White);
#endif
        }
        else if (Screen == Screen.Paused)
        {
            _art.Text(_sb, "PAUSED", new Vector2(C, 600), 13, Color.White);
            _art.Text(_sb, "TAP TO CONTINUE", new Vector2(C, 720), 5, Color.White);
        }
        else if (Screen == Screen.GameOver)
        {
            DrawGameOver();
        }
    }

    private void DrawGameOver()
    {
        float drop = 1 - MathF.Pow(1 - Math.Min(1, _stateTime * 3), 3);
        _art.Text(_sb, "GAME OVER", new Vector2(C, MathHelper.Lerp(-200, 150, drop)), 12, Art.Red);

        var panel = new Rectangle(50, 245, 668, 280);
        panel.Offset(0, (int)((1 - drop) * 900));
        _art.Panel(_sb, panel);
        int y = panel.Y;
        int shown = (int)Math.Min(_run.Score, _run.Score * Math.Min(1, _stateTime / 0.8f));
        _art.Text(_sb, _daily ? "DAILY BEST" : "BEST", new Vector2(200, y + 52), 5, Art.Navy, false);
        _art.Text(_sb, (_daily ? _save.DailyBest : _save.Best).ToString(), new Vector2(200, y + 125), 9, Art.Navy, false);
        _art.Text(_sb, _daily ? "DAILY" : "SCORE", new Vector2(568, y + 52), 5, Art.Navy, false);
        _art.Text(_sb, shown.ToString(), new Vector2(568, y + 125), 11, Art.Navy, false);
        if ((_daily ? _newDailyBest : _newBest) && _time % 0.8f < 0.55f)
        {
            _art.Text(_sb, "NEW BEST!", new Vector2(C, y + 198), 5.5f, Art.Red, false);
        }
        else
        {
            _art.Text(_sb, $"FLOORS {_run.FloorsPassed}   COMBO X{_run.BestCombo}", new Vector2(C, y + 198), 4, Art.Navy, false);
        }

        _art.Text(_sb, _globalStatus, new Vector2(C, y + 248), 3.5f, Art.Navy, false);

        var missions = new Rectangle(50, 548, 668, 320);
        missions.Offset(0, (int)((1 - drop) * 1100));
        _art.Panel(_sb, missions);
        string title = _missionPaid > 0 ? $"MISSIONS  +{_missionPaid} BANANAS" : "MISSIONS";
        _art.Text(_sb, title, new Vector2(C, missions.Y + 42), 4.2f, _missionPaid > 0 ? Art.Red : Art.Navy, false);
        for (int i = 0; i < _missionRows.Count; i++)
        {
            MissionRow row = _missionRows[i];
            float ry = missions.Y + 108 + (i * 74);
            float left = missions.X + 30, right = missions.Right - 30;
            _art.Rect(_sb, left - 10, ry - 30, right - left + 20, 64, Art.Navy * 0.06f);

            // A completed mission shows its reward for a moment, then the new mission in its place.
            bool swapped = row.Done && row.Next != null && _stateTime > 2.2f;
            string text = swapped ? row.Next! : row.Text;
            string status = swapped ? "NEW!" : row.Done ? $"DONE +{row.Reward}" : $"{row.Have}/{row.Need}";
            Color statusColor = row.Done && !swapped ? new Color(40, 150, 40) : swapped ? Art.Red : Art.Navy;
            float statusWidth = _art.Measure(status, 3.6f).X;
            float px = Math.Min(3.4f, 3.4f * (right - left - statusWidth - 24) / Math.Max(1, _art.Measure(text, 3.4f).X));
            _art.Text(_sb, text, new Vector2(left + (_art.Measure(text, px).X / 2), ry - 6), px, Art.Navy, false);
            _art.Text(_sb, status, new Vector2(right - (statusWidth / 2), ry - 6), 3.6f, statusColor, false);
            float progress = swapped ? 0 : row.Done ? 1 : row.Have / (float)Math.Max(1, row.Need);
            _art.Rect(_sb, left, ry + 18, right - left, 7, Art.Navy * 0.12f);
            _art.Rect(_sb, left, ry + 18, (right - left) * progress, 7, row.Done ? new Color(80, 190, 60) : Art.Yellow);
        }

        if (drop >= 1)
        {
            Button(AgainButton, "PLAY AGAIN");
            Button(MenuLeftButton, "MENU");
            Button(ScoresRightButton, "SCORES");
        }
    }

    private void DrawMenu()
    {
        float bounce = MathF.Abs(MathF.Sin(_time * 2.4f)) * 14;
        float wobble = MathF.Sin(_time * 2.2f);
        float intro = Math.Min(1, _stateTime * 3);
        float pop = 1 + (2.7f * MathF.Pow(intro - 1, 3)) + (1.7f * MathF.Pow(intro - 1, 2));
        _sb.Draw(_art.Logo, new Vector2(C, 250 - (bounce * 0.3f)), null, Color.White, wobble * 0.025f,
            new Vector2(_art.Logo.Width, _art.Logo.Height) / 2, 0.98f * pop * (1 + (wobble * 0.015f)), SpriteEffects.None, 0);
        _art.MonkeySprite(_sb, new Vector2(200, 520 + (MathF.Sin(_time * 2) * 20)), 0, _time, 1.4f, MathF.Sin(_time * 1.6f) * 0.35f);
        _art.BananaSprite(_sb, new Vector2(380, 600), _time, true, 1);
        Button(SoundButton, "", c => _art.SpeakerIcon(_sb, c, _save.SoundOn, _time));
        if (Vibrate != null)
        {
            Button(VibrateButton, "", c => PhoneIcon(c, _save.VibrateOn));
        }

        _art.Text(_sb, $"BEST {_save.Best}", new Vector2(C, 680), 5, Color.White);
        Button(PlayButton, "", c => _art.PlayIcon(_sb, c));
        Button(ScoresButton, "", c => _art.PodiumIcon(_sb, c));
        Button(DailyButton, "DAILY");
        Button(HowToButton, "HOW TO PLAY");
        Button(SkinsButton, "SKINS");
        Button(StatsButton, "STATS");
        Button(AboutButton, "ABOUT");
        _art.Text(_sb, "© 2014-2026 SAHIN OZDEMIR", new Vector2(C, 1215), 4, Color.White);
    }

    // A phone with buzz marks, crossed out when vibration is off.
    private void PhoneIcon(Vector2 c, bool on)
    {
        _art.Rect(_sb, c.X - 18, c.Y - 30, 36, 60, Color.White);
        _art.Rect(_sb, c.X - 12, c.Y - 22, 24, 40, new Color(60, 160, 245));
        float wiggle = on ? MathF.Sin(_time * 30) * 2 : 0;
        foreach (float side in new[] { -1f, 1f })
        {
            _art.Line(_sb, new Vector2(c.X + (side * 30) + wiggle, c.Y - 16), new Vector2(c.X + (side * 38) + wiggle, c.Y), 5, Color.White);
            _art.Line(_sb, new Vector2(c.X + (side * 38) + wiggle, c.Y), new Vector2(c.X + (side * 30) + wiggle, c.Y + 16), 5, Color.White);
        }

        if (!on)
        {
            _art.Line(_sb, c + new Vector2(-40, -36), c + new Vector2(40, 36), 8, Art.Red);
        }
    }

    private void DrawScores()
    {
        _art.Text(_sb, "SCORES", new Vector2(C, 170), 13, Art.Title);
        _art.Button(_sb, AllTimeTab, "ALL TIME", false, null, 5, _scoresDaily ? null : new Color(110, 205, 60));
        _art.Button(_sb, TodayTab, "TODAY", false, null, 5, _scoresDaily ? new Color(110, 205, 60) : null);
        var panel = new Rectangle(50, 400, 668, 600);
        _art.Panel(_sb, panel);
        int mineBest = _scoresDaily ? DailyBest : _save.Best;
        string? message = !_scoreboard.Enabled ? $"THE WORLD BOARD IS\nNOT SET UP IN THIS BUILD\n\nYOUR BEST: {mineBest}"
            : _scoresTask != null ? "LOADING..."
            : _scores == null ? "WORLD BOARD UNREACHABLE\nCHECK YOUR CONNECTION"
            : _scores.Top.Count == 0 ? (_scoresDaily ? "NO DAILY SCORES YET\nPLAY TODAY'S DROP!" : "NO SCORES YET\nBE THE FIRST!") : null;
        if (message != null)
        {
            _art.Text(_sb, message, panel.Center.ToVector2(), 4, Art.Navy, false);
        }
        else
        {
            // Outside the top 100: pin the player's own rank to the bottom of the panel.
            bool pinned = _scores!.MyRank is int mine && !_scores.Top.Any(e => e.Me);
            float bottom = panel.Bottom - (pinned ? 80 : 30);
            if (pinned)
            {
                float py = panel.Bottom - 40;
                _art.Rect(_sb, panel.X + 12, py - 22, panel.Width - 24, 44, Art.Yellow * 0.7f);
                Left($"{_scores.MyRank}.", panel.X + 30, py);
                Left(string.IsNullOrEmpty(_save.Name) ? "YOU" : _save.Name, panel.X + 140, py);
                string mineText = $"{mineBest} PTS";
                Left(mineText, panel.Right - 30 - _art.Measure(mineText, 4).X, py);
            }

            float content = _scores.Top.Count * 44;
            float view = bottom - panel.Y - 30;
            if (content > view)
            {
                float bar = Math.Max(40, view * view / content);
                float at = panel.Y + 30 + ((view - bar) * (_scroll / Math.Max(1, content - view)));
                _art.Rect(_sb, panel.Right - 16, panel.Y + 30, 6, view, Art.Navy * 0.12f);
                _art.Rect(_sb, panel.Right - 16, at, 6, bar, Art.Navy * 0.5f);
            }

            foreach (ScoreEntry entry in _scores!.Top)
            {
                float y = panel.Y + 50 + ((entry.Rank - 1) * 44) - _scroll;
                if (y < panel.Y + 30 || y > bottom)
                {
                    continue;
                }

                if (entry.Me)
                {
                    _art.Rect(_sb, panel.X + 12, y - 20, panel.Width - 24, 40, Art.Yellow * 0.7f);
                }

                Left($"{entry.Rank}.", panel.X + 30, y);
                Left(entry.Name, panel.X + 140, y);
                string score = $"{entry.Score} PTS";
                Left(score, panel.Right - 30 - _art.Measure(score, 4).X, y);
            }
        }

        if (_scoreboard.Enabled)
        {
            string who = string.IsNullOrEmpty(_save.Name) ? "TAP HERE TO CHOOSE YOUR NAME" : $"PLAYING AS {_save.Name} - TAP TO CHANGE";
            _art.Text(_sb, who, NameLine.Center.ToVector2(), 3, Color.White);
        }

        Button(BackButton, "MENU");
    }

    private void DrawAbout()
    {
        _art.Text(_sb, "ABOUT", new Vector2(C, 150), 14, Art.Title);
        var panel = new Rectangle(50, 270, 668, 650);
        _art.Panel(_sb, panel);
        float y = panel.Y;
        _art.Text(_sb, "DROP MONKEY", new Vector2(C, y + 70), 8, Art.Navy, false);
        _art.Text(_sb, $"VERSION {Version}", new Vector2(C, y + 130), 4, Art.Navy, false);
        _art.Text(_sb, "CREATED BY", new Vector2(C, y + 205), 4, Art.Navy, false);
        _art.Text(_sb, Author.ToUpperInvariant(), new Vector2(C, y + 260), 7, Art.Navy, false);
        _art.Text(_sb, "FIRST RELEASED IN 2014 FOR\nWINDOWS PHONE AND ANDROID\n\nREMASTERED IN 2026 FOR\nWINDOWS AND ANDROID", new Vector2(C, y + 385), 3.2f, Art.Navy, false);
        _art.Text(_sb, "© 2014-2026 SAHIN OZDEMIR", new Vector2(C, y + 520), 3.5f, Art.Navy, false);
        _art.Text(_sb, "CODE AND ART: MIT LICENSE", new Vector2(C, y + 565), 3.5f, Art.Navy, false);
        _art.Text(_sb, "THANKS FOR PLAYING!", new Vector2(C, y + 612), 4, Art.Red, false);
        Button(GitHubButton, "GITHUB");
        Button(KofiButton, "KO-FI");
        Button(BackButton, "MENU");
    }

    private void DrawSkins()
    {
        _art.Text(_sb, "SKINS", new Vector2(C, 150), 14, Art.Title);
        _art.Panel(_sb, SkinsPanel);
        int bank = Progress.Bank(_save);
        _art.Text(_sb, $"BANANAS EARNED: {bank}", new Vector2(C, SkinsPanel.Y + 55), 4.5f, Art.Navy, false);
        for (int i = 0; i < Progress.Skins.Length; i++)
        {
            Rectangle cell = SkinCell(i);
            Skin skin = Progress.Skins[i];
            bool unlocked = Progress.Unlocked(_save, i);
            if (_save.Skin == i)
            {
                _art.Rect(_sb, cell.X, cell.Y, cell.Width, cell.Height, Art.Yellow * 0.6f);
            }

            float bob = _save.Skin == i ? MathF.Sin(_time * 3) * 8 : 0;
            _art.MonkeySprite(_sb, new Vector2(cell.Center.X, cell.Y + 120 + bob), 0, _time + i, 1.05f, 0, false, i, unlocked ? null : new Color(40, 50, 80) * 0.7f);
            _art.Text(_sb, skin.Name, new Vector2(cell.Center.X, cell.Y + 235), 4.2f, Art.Navy, false);
            string state = _save.Skin == i ? "WEARING" : unlocked ? "TAP TO WEAR" : $"{skin.Cost} BANANAS";
            _art.Text(_sb, state, new Vector2(cell.Center.X, cell.Y + 278), 3, unlocked ? Art.Navy : Art.Red, false);
        }

        _art.Text(_sb, "BANANAS AND MISSIONS UNLOCK NEW HELMETS", new Vector2(C, SkinsPanel.Bottom + 35), 3, Color.White);
        Button(BackButton, "MENU");
    }

    // How to play, a page at a time: steering, fever, power-ups, floors, then hazards and missions.
    private void DrawHowTo()
    {
        string[] titles = ["STEERING", "BANANA FEVER", "POWER-UPS", "FLOORS", "MORE TO KNOW"];
        _art.Text(_sb, "HOW TO PLAY", new Vector2(C, 70), 4.5f, Color.White);
        _art.Text(_sb, titles[_page], new Vector2(C, 150), Math.Min(10, 10 * (W - 60) / _art.Measure(titles[_page], 10).X), Art.Title);
        var panel = new Rectangle(50, 240, 668, 800);
        switch (_page)
        {
            case 0:
                _art.Panel(_sb, panel);
                float sway = MathF.Sin(_time * 2.4f) * 120;
                _art.MonkeySprite(_sb, new Vector2(C + sway, 360), MathF.Cos(_time * 2.4f) * 400, _time, 1.1f);
                _art.Hand(_sb, new Vector2(C + sway, 500));
#if ANDROID
                string brake = "SLIDE YOUR FINGER UP A LITTLE\nWHILE STEERING TO BRAKE";
#else
                string brake = "HOLD UP OR W TO BRAKE";
#endif
                _art.Text(_sb, $"DRAG LEFT AND RIGHT TO STEER\nTHROUGH THE GAPS\n\n{brake}\nTHE BRAKE BAR REFILLS SLOWLY\n\nEACH FLOOR: 1 POINT\nBANANAS: POINTS AND A COMBO\nJUST SCRAPE THROUGH: CLOSE CALL +2",
                    new Vector2(C, 790), 3.5f, Art.Navy, false);
                break;

            case 1:
                _art.Panel(_sb, panel);
                for (int i = 0; i < 5; i++)
                {
                    _art.BananaSprite(_sb, new Vector2(170 + (i * 107), 320), _time + (i * 0.3f), false, 0.9f);
                }

                var monkey = new Vector2(C, 510);
                _art.Halo(_sb, monkey, 170 + (MathF.Sin(_time * 16) * 20), Art.Gold * 0.55f);
                _art.MonkeySprite(_sb, monkey, 0, _time, 1.1f);
                FeverRing(monkey, 1 - (_time % DropRun.FeverSeconds / DropRun.FeverSeconds), 110);
                _art.Text(_sb, "GRAB 10 BANANAS IN A ROW\nWITHOUT MISSING ONE\n\nFOR 6 SECONDS YOU SCORE DOUBLE\nAND SMASH THROUGH FLOORS,\nBIRDS AND COCONUTS\n\nTHE GOLD RING IS THE TIME LEFT:\nWHEN IT BLINKS, FEVER ENDS",
                    new Vector2(C, 830), 3.5f, Art.Navy, false);
                break;

            case 2:
                _art.Panel(_sb, panel);
                for (int i = 0; i < PowerNames.Length; i++)
                {
                    float y = 320 + (i * 150);
                    _art.PowerUpSprite(_sb, new Vector2(150, y), _time + i, i, 0.9f);
                    Left(PowerNames[i], 235, y - 22);
                    _art.Text(_sb, PowerHelp[i], new Vector2(235 + (_art.Measure(PowerHelp[i], 3).X / 2), y + 22), 3, Art.Navy * 0.8f, false);
                }

                break;

            case 3:
                (FloorKind Kind, string Text)[] floors =
                [
                    (FloorKind.Moving, "ARROWS: THE GAP SLIDES, OR SLIDES AND WAITS"),
                    (FloorKind.Closing, "CLOSING: THE GAP NARROWS AS YOU COME"),
                    (FloorKind.Bouncy, "BOUNCY: THROWS YOU BACK UP ONCE"),
                    (FloorKind.TwoGap, "TWO GAPS: THE NARROW ONE HIDES GOLD"),
                    (FloorKind.Cracked, "CRACKED: BREAKS, BUT SCORES NOTHING"),
                ];
                for (int i = 0; i < floors.Length; i++)
                {
                    float y = 300 + (i * 160);
                    _art.Text(_sb, floors[i].Text, new Vector2(C, y - 54), Math.Min(3.6f, 3.6f * (W - 40) / _art.Measure(floors[i].Text, 3.6f).X), Color.White);
                    _art.FloorSprite(_sb, SampleFloor(floors[i].Kind, y), _time);
                }

                break;

            default:
                _art.Panel(_sb, panel);
                _art.BirdSprite(_sb, new Hazard { Kind = HazardKind.Bird, X = 150, Y = 330, VX = 1 }, _time);
                Left("BIRDS FLY ACROSS:", 250, 310);
                Left("DODGE THEM", 250, 352);
                _art.CoconutSprite(_sb, new Vector2(150, 480), _time);
                Left("COCONUTS FALL FROM", 250, 460);
                Left("ABOVE: A RED ! WARNS", 250, 502);
                _art.Text(_sb, "MISSIONS", new Vector2(C, 610), 5, Art.Red, false);
                _art.Text(_sb, "EVERY RUN CAN COMPLETE MISSIONS\nTHEIR BANANAS UNLOCK SKINS\nSEE THEM AFTER EACH RUN", new Vector2(C, 700), 3.4f, Art.Navy, false);
                _art.Text(_sb, "DAILY DROP", new Vector2(C, 830), 5, Art.Red, false);
                _art.Text(_sb, "THE SAME FALL FOR EVERYONE\nA NEW ONE EVERY DAY", new Vector2(C, 905), 3.4f, Art.Navy, false);
                break;
        }

        for (int i = 0; i < HowToPages; i++)
        {
            _art.Disc(_sb, new Vector2(C - ((HowToPages - 1) * 18) + (i * 36), 1072), i == _page ? 11 : 7, i == _page ? Color.White : Color.White * 0.45f);
        }

        if (_page > 0)
        {
            Button(PrevButton, "<");
        }

        if (_page < HowToPages - 1)
        {
            Button(NextButton, ">");
        }

        Button(BackButton, "MENU");
    }

    // An example floor for the floors page, animated where its kind moves.
    private Floor SampleFloor(FloorKind kind, float y)
    {
        var floor = new Floor { Kind = kind, Y = y, Number = (int)kind, GapCenter = 560, GapWidth = 190 };
        switch (kind)
        {
            case FloorKind.Moving:
                floor.DriftAmplitude = 120;
                floor.DriftPhase = _time * 1.6f;
                floor.GapCenter = C + (MathF.Sin(floor.DriftPhase) * 120);
                break;
            case FloorKind.Closing:
                floor.GapCenter = C;
                floor.GapWidth = 150 + (80 * (0.5f + (0.5f * MathF.Cos(_time * 2))));
                break;
            case FloorKind.TwoGap:
                floor.SideCenter = 190;
                floor.SideWidth = 120;
                break;
            case FloorKind.Cracked:
                floor.SideCenter = 220;
                floor.SideWidth = 220;
                break;
        }

        floor.BaseCenter = floor.GapCenter;
        floor.BaseWidth = floor.GapWidth;
        return floor;
    }

    private void DrawStats()
    {
        _art.Text(_sb, "STATS", new Vector2(C, 140), 14, Art.Title);
        var panel = new Rectangle(50, 245, 668, 820);
        _art.Panel(_sb, panel);
        TimeSpan played = TimeSpan.FromSeconds(_save.SecondsPlayed);
        (string Label, string Value)[] rows =
        [
            ("RUNS", $"{_save.Runs}"),
            ("TIME FALLING", played.TotalHours >= 1 ? $"{(int)played.TotalHours}H {played.Minutes}M" : $"{played.Minutes}M {played.Seconds}S"),
            ("BEST SCORE", $"{_save.Best}"),
            ("TODAY'S DAILY BEST", $"{DailyBest}"),
            ("DEEPEST FALL", $"{_save.BestFloors} FLOORS"),
            ("FLOORS FALLEN", $"{_save.TotalFloors}"),
            ("BANANAS", $"{_save.TotalBananas}"),
            ("GOLDEN BANANAS", $"{_save.GoldenBananas}"),
            ("BEST COMBO", $"X{_save.BestCombo}"),
            ("CLOSE CALLS", $"{_save.CloseCalls}"),
            ("POWER-UPS", $"{_save.PowerUps}"),
            ("FLOORS SMASHED", $"{_save.Smashes}"),
            ("BANANA FEVERS", $"{_save.Fevers}"),
            ("MISSIONS DONE", $"{_save.MissionsDone}"),
        ];
        for (int i = 0; i < rows.Length; i++)
        {
            float y = panel.Y + 50 + (i * 51);
            if (i % 2 == 0)
            {
                _art.Rect(_sb, panel.X + 16, y - 24, panel.Width - 32, 48, Art.Navy * 0.06f);
            }

            Left(rows[i].Label, panel.X + 34, y);
            Left(rows[i].Value, panel.Right - 34 - _art.Measure(rows[i].Value, 4).X, y);
        }

        Button(BackButton, "MENU");
    }

    private void DrawNameEntry()
    {
        _art.Panel(_sb, new Rectangle(70, 380, 628, 450));
        _art.Text(_sb, "YOUR NAME", new Vector2(C, 460), 7, Art.Navy, false);
        _art.Frame(_sb, NameBox, Color.White, Color.White);
        string caret = _time % 1 < 0.5f ? "_" : " ";
        _art.Text(_sb, _nameDraft + caret, NameBox.Center.ToVector2(), 5, Art.Navy, false);
#if ANDROID
        _art.Text(_sb, "TAP THE BOX TO TYPE", new Vector2(C, 665), 3.5f, Art.Navy, false);
#else
        _art.Text(_sb, "TYPE, THEN PRESS ENTER", new Vector2(C, 665), 3.5f, Art.Navy, false);
#endif
        Button(NameOkButton, "OK");
    }

    private void Left(string text, float x, float y) =>
        _art.Text(_sb, text, new Vector2(x + (_art.Measure(text, 4).X / 2), y), 4, Art.Navy, false);

    // Buttons pop in one after another (top to bottom) whenever a screen opens.
    private void Button(Rectangle r, string label, Action<Vector2>? icon = null)
    {
        float t = Math.Clamp((_stateTime - (r.Y / 4000f)) * 4, 0, 1);
        float s = 1 + (2.7f * MathF.Pow(t - 1, 3)) + (1.7f * MathF.Pow(t - 1, 2));
        var scaled = new Rectangle((int)(r.Center.X - (r.Width * s / 2)), (int)(r.Center.Y - (r.Height * s / 2)), (int)(r.Width * s), (int)(r.Height * s));
        bool primary = r == PlayButton || r == AgainButton || r == NameOkButton;
        Color? tint = primary ? new Color(110, 205, 60) : r == DailyButton ? new Color(255, 160, 30) : null;
        if (s > 0.05f)
        {
            _art.Button(_sb, scaled, label, _input.Down && r.Contains(_input.Position), icon, 7, tint);
        }
    }

    // Shown on the game over screen: what each mission asked, how far the run got, and the
    // mission that replaced it if it was done.
    private sealed record MissionRow(string Text, int Have, int Need, bool Done, int Reward, string? Next);

    private sealed record Toast(string Title, string Detail, Color Color, float Seconds, bool Major);
}

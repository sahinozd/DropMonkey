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
public enum Screen { Menu, Ready, Playing, Paused, Crashed, GameOver, Scores, About }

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
    private static readonly Rectangle AboutButton = new(234, 960, 300, 130);
    private static readonly Rectangle SoundButton = new(550, 440, 170, 130);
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
    private float _banner;
    private string _bannerText = "";
    private static readonly string[] ZoneNames = ["BRICK SKY", "JUNGLE", "ICE PEAKS", "GOLDEN NIGHT"];
    private static readonly string[] PowerNames = ["SHIELD!", "MAGNET!", "SLOW MOTION!"];
    private static readonly Color[] PowerColors = [new(70, 170, 255), new(255, 80, 80), new(170, 100, 255)];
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
        _banner = Math.Max(0, _banner - dt);
        _fade = Math.Max(0, _fade - (dt * 4));
        _scorePop = Math.Max(0, _scorePop - (dt * 5));
        if (_run.Score != _lastScore)
        {
            _scorePop = _run.Score > _lastScore ? 1 : 0;
            _lastScore = _run.Score;
        }

        bool inRun = Screen is Screen.Ready or Screen.Playing or Screen.Paused;
        _scenery.Depth = MathHelper.Lerp(_scenery.Depth, inRun || Screen is Screen.Crashed or Screen.GameOver ? _run.Depth : 0, dt * 2);
        _scenery.Rush = Screen == Screen.Playing ? 0.45f + (_run.Depth * 0.55f) : 0;
        float pan = Screen is Screen.Ready or Screen.Playing or Screen.Crashed ? _run.MonkeyX - (DropRun.Width / 2) : 0;
        _scenery.Pan += (pan - _scenery.Pan) * (1 - MathF.Exp(-6 * dt));
        _scenery.Update(dt, Screen switch { Screen.Playing => _run.Speed * _run.TimeScale, Screen.Paused => 0, Screen.Crashed => 60, _ => 150 });
        _sound.Ambience(Screen is Screen.Ready or Screen.Playing, _run.Depth);
        base.Update(gameTime);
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
                    StartRun();
                }
                else if (_input.TappedIn(ScoresButton))
                {
                    OpenScores();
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
                    StartRun();
                }
                else if (_input.TappedIn(ScoresRightButton))
                {
                    OpenScores();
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
    }

    private void HandleEvents()
    {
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
                        _banner = 1.4f;
                        _bannerText = "SPEED UP!";
                        _flash = 0.6f;
                    }

                    break;
                case RunEventKind.Banana:
                case RunEventKind.GoldenBanana:
                    bool gold = e.Kind == RunEventKind.GoldenBanana;
                    _sound.Banana(_run.Combo, gold);
                    _scenery.Burst(at, gold ? Art.Gold : Art.Yellow, gold ? 30 : 16, gold ? 520 : 380, 400);
                    _popups.Add(($"+{e.Points}" + (_run.Combo > 1 ? $" X{_run.Combo}" : ""), at - new Vector2(0, 40), gold ? Art.Gold : Art.Yellow, 0.9f));
                    break;
                case RunEventKind.BananaMissed:
                    _popups.Add(("COMBO LOST", new Vector2(C, 240 + HudTop - Lift), Color.White, 0.8f));
                    break;
                case RunEventKind.PowerUp:
                    _sound.PowerUp();
                    _scenery.Burst(at, PowerColors[e.Points], 26, 480, 300);
                    _popups.Add((PowerNames[e.Points], at - new Vector2(0, 60), PowerColors[e.Points], 1.1f));
                    _flash = 0.25f;
                    break;
                case RunEventKind.ShieldBreak:
                    _sound.Smash();
                    _shake = 0.7f;
                    _flash = 0.5f;
                    _scenery.Burst(at + new Vector2(0, 30), new Color(200, 120, 60), 40, 700);
                    _scenery.Burst(at, new Color(150, 210, 255), 24, 520, 200);
                    _popups.Add(("SMASH!", new Vector2(_run.MonkeyX, DropRun.MonkeyY - 120), Color.White, 1));
                    break;
                case RunEventKind.NearMiss:
                    _sound.NearMiss();
                    _scenery.Burst(at, Art.Lime, 14, 360, -100);
                    _popups.Add(("CLOSE CALL! +2", at + new Vector2(0, -110), Art.Lime, 1));
                    break;
                case RunEventKind.ZoneReached:
                    _sound.SpeedUp();
                    _banner = 2.2f;
                    _bannerText = $"ZONE {e.Points + 1}\n{ZoneNames[e.Points]}";
                    _flash = 0.7f;
                    _scenery.ConfettiShower();
                    break;
                case RunEventKind.Crash:
                    _sound.Crash();
                    _shake = 1;
                    _flash = 0.4f;
                    _scenery.Burst(at, new Color(160, 100, 40), 24, 600);
                    _scenery.Burst(at, Color.White, 12, 420);
                    break;
            }
        }
    }

    private void StartRun()
    {
        _run = new DropRun();
        Array.Fill(_trail, new Vector2(C, -DropRun.MaxHeight));
        _popups.Clear();
        Go(Screen.Ready);
    }

    private void FinishRun()
    {
        _newBest = _run.Score > _save.Best;
        if (_newBest)
        {
            _scenery.ConfettiShower();
        }

        _save.Best = Math.Max(_save.Best, _run.Score);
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

    private void Submit()
    {
        _globalStatus = "SENDING TO THE WORLD BOARD...";
        _submitTask = _scoreboard.SubmitAsync(_save.PlayerId, _save.Name, _run.Score, _run.Elapsed);
    }

    private void PollSubmit()
    {
        if (_submitTask is not { IsCompleted: true })
        {
            return;
        }

        SubmitResult? result = _submitTask.Result;
        _submitTask = null;
        _globalStatus = result switch
        {
            null => "OFFLINE - SCORE KEPT ON THIS DEVICE",
            { Accepted: false } => "SCORE NOT ACCEPTED",
            { Rank: int rank } => $"WORLD RANK #{rank}!",
            _ => "NOT IN THE WORLD TOP 100 YET",
        };
    }

    private void OpenScores()
    {
        _scores = null;
        _scroll = 0;
        _scoresTask = _scoreboard.Enabled ? _scoreboard.GetTopAsync(_save.PlayerId) : null;
        Go(Screen.Scores);
    }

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
        if (screen is Screen.Menu or Screen.Scores or Screen.About or Screen.Ready)
        {
            _fade = 1;
        }

        Screen = screen;
        _stateTime = 0;
    }

    private void UpdateViewport()
    {
        Rectangle b = GraphicsDevice.PresentationParameters.Bounds;
        int height = ExportDirectory != null || b.Width <= 0 ? H : Math.Clamp((int)MathF.Round(W * b.Height / (float)b.Width), H, (int)DropRun.MaxHeight);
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

    // Restarts the sprite batch with everything moved down by dy, plus the screen shake.
    private void Layer(float dy)
    {
        _sb.End();
        _sb.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: Matrix.CreateTranslation(_shakeOffset.X, _shakeOffset.Y + dy, 0));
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

        _popups.Clear();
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
        foreach ((int kind, float left, float total) in new[] { (0, _run.Shielded ? 1f : 0, 1f), (1, _run.MagnetTime, DropRun.MagnetSeconds), (2, _run.SlowTime, DropRun.SlowSeconds) })
        {
            if (left <= 0)
            {
                continue;
            }

            _sb.Draw(_art.Powers[kind], at, null, Color.White, 0, new Vector2(64), 0.5f, SpriteEffects.None, 0);
            _art.Rect(_sb, at.X - 32, at.Y + 38, 64, 8, Color.Black * 0.35f);
            _art.Rect(_sb, at.X - 32, at.Y + 38, 64 * (left / total), 8, PowerColors[kind]);
            at.X += 90;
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

        Layer(Lift);
        foreach (Banana b in _run.Bananas.Where(b => !b.Taken))
        {
            _art.BananaSprite(_sb, new Vector2(b.X, b.Y), _time, b.Golden);
        }

        foreach (PowerUp p in _run.PowerUps.Where(p => !p.Taken))
        {
            _art.PowerUpSprite(_sb, new Vector2(p.X, p.Y), _time, (int)p.Kind);
        }

        foreach (Floor f in _run.Floors)
        {
            _art.FloorSprite(_sb, f, _time);
        }

        if (Screen == Screen.Playing)
        {
            for (int i = _trail.Length - 1; i > 0; i--)
            {
                _sb.Draw(_art.Monkey, _trail[i] - new Vector2(0, i * 18), new Rectangle(0, 0, 240, 240), Color.White * (0.1f / i), 0, new Vector2(120), 0.67f, SpriteEffects.None, 0);
            }
        }

        if (_run.MagnetTime > 0 && !crashed)
        {
            float k = Math.Min(1, _run.MagnetTime);
            _art.Halo(_sb, new Vector2(_run.MonkeyX, monkeyY), 150 + (MathF.Sin(_time * 12) * 14), new Color(255, 80, 80) * 0.3f * k);
        }

        _art.MonkeySprite(_sb, new Vector2(_run.MonkeyX, monkeyY), crashed ? 0 : _run.Velocity, _time, 1.2f, Screen == Screen.Crashed ? _stateTime * 9 : 0, crashed);
        if (_run.Shielded && !crashed)
        {
            _art.ShieldBubble(_sb, new Vector2(_run.MonkeyX, monkeyY), _time);
        }

        Layer(0);
        _scenery.DrawFront(_sb, _art);
        if (_run.SlowTime > 0)
        {
            _art.Rect(_sb, 0, 0, W, _h, new Color(120, 80, 255) * 0.14f * Math.Min(1, _run.SlowTime));
        }

        DrawPowerTimers();

        Layer(Lift);
        foreach ((string text, Vector2 at, Color color, float life) in _popups)
        {
            _art.Text(_sb, text, at, 5, color * Math.Min(1, life * 3));
        }

        Layer(0);
        if (Screen is Screen.Playing or Screen.Paused or Screen.Crashed)
        {
            _art.Text(_sb, _run.Score.ToString(), new Vector2(C, 100 + HudTop), 12 * (1 + (_scorePop * 0.35f)), Color.White);
            if (_run.Combo > 1)
            {
                _art.Text(_sb, $"BANANA COMBO X{_run.Combo}", new Vector2(C, 180 + HudTop), 4, Art.Yellow);
            }
        }

        if (Screen == Screen.Paused)
        {
            _art.Rect(_sb, 0, 0, W, _h, Color.Black * 0.45f);
        }

        Layer(MenuY);
        if (_banner > 0)
        {
            float pop = Math.Min(1, (2.2f - _banner) * 6);
            _art.Text(_sb, _bannerText, new Vector2(C, 640), (_bannerText.Contains('\n') ? 10 : 11) * pop, Art.Lime * Math.Min(1, _banner * 3));
        }

        if (Screen == Screen.Ready)
        {
            _art.Text(_sb, "GET\nREADY", new Vector2(C, 660), 15 + MathF.Sin(_time * 6), Art.Lime);
            float sway = MathF.Sin(_time * 3) * 110;
            _art.Hand(_sb, new Vector2(C + sway, 900));
            _art.Text(_sb, "DRAG TO STEER", new Vector2(C, 1110), 5, Color.White);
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
        _art.Text(_sb, "GAME\nOVER", new Vector2(C, MathHelper.Lerp(-200, 260, drop)), 16, Art.Red);

        var panel = new Rectangle(50, 450, 668, 400);
        panel.Offset(0, (int)((1 - drop) * 900));
        _art.Panel(_sb, panel);
        int y = panel.Y;
        int shown = (int)Math.Min(_run.Score, _run.Score * Math.Min(1, _stateTime / 0.8f));
        _art.Text(_sb, "BEST\nSCORE", new Vector2(200, y + 90), 6, Art.Navy, false);
        _art.Text(_sb, _save.Best.ToString(), new Vector2(200, y + 190), 9, Art.Navy, false);
        _art.Text(_sb, "SCORE", new Vector2(568, y + 108), 6, Art.Navy, false);
        _art.Text(_sb, shown.ToString(), new Vector2(568, y + 190), 11, Art.Navy, false);
        if (_newBest && _time % 0.8f < 0.55f)
        {
            _art.Text(_sb, "NEW BEST!", new Vector2(C, y + 270), 6, Art.Red, false);
        }
        else
        {
            _art.Text(_sb, $"FLOORS {_run.FloorsPassed}   COMBO X{_run.BestCombo}", new Vector2(C, y + 270), 4, Art.Navy, false);
        }

        _art.Text(_sb, _globalStatus, new Vector2(C, y + 340), 3.5f, Art.Navy, false);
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
        _art.Text(_sb, $"BEST {_save.Best}", new Vector2(C, 680), 5, Color.White);
        Button(PlayButton, "", c => _art.PlayIcon(_sb, c));
        Button(ScoresButton, "", c => _art.PodiumIcon(_sb, c));
        Button(AboutButton, "ABOUT");
        _art.Text(_sb, "© 2014-2026 SAHIN OZDEMIR", new Vector2(C, 1215), 4, Color.White);
    }

    private void DrawScores()
    {
        _art.Text(_sb, "GLOBAL\nSCORE", new Vector2(C, 220), 14, Art.Title);
        var panel = new Rectangle(50, 400, 668, 600);
        _art.Panel(_sb, panel);
        string? message = !_scoreboard.Enabled ? $"THE WORLD BOARD IS\nNOT SET UP IN THIS BUILD\n\nYOUR BEST: {_save.Best}"
            : _scoresTask != null ? "LOADING..."
            : _scores == null ? "WORLD BOARD UNREACHABLE\nCHECK YOUR CONNECTION"
            : _scores.Top.Count == 0 ? "NO SCORES YET\nBE THE FIRST!" : null;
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
                string mineText = $"{_save.Best} PTS";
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
        Color? tint = primary ? new Color(110, 205, 60) : null;
        if (s > 0.05f)
        {
            _art.Button(_sb, scaled, label, _input.Down && r.Contains(_input.Position), icon, 7, tint);
        }
    }

}

using DropMonkey.Gameplay;
using DropMonkey.Graphics;
using DropMonkey.Input;
using DropMonkey.Services;

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace DropMonkey;

/// <summary>The screens the game moves between.</summary>
public enum Screen { Menu, Ready, Playing, Paused, Crashed, GameOver, Scores }

/// <summary>Drop Monkey: steer a falling monkey through the gaps and grab bananas on the way down.</summary>
public sealed class Game1 : Game
{
    private const int W = (int)DropRun.Width;
    private const int H = (int)DropRun.Height;
    private static readonly Color Primary = new(255, 196, 40);
    private static readonly Color Secondary = new(255, 255, 255);

    private readonly GraphicsDeviceManager _graphics;
    private readonly PointerInput _input = new();
    private readonly ScoreboardClient _scoreboard = new();
    private readonly List<(string Text, Vector2 At, Color Color, float Life)> _popups = [];
    private SpriteBatch _sb = null!;
    private RenderTarget2D _target = null!;
    private Art _art = null!;
    private Scenery _scenery = null!;
    private GameSound _sound = null!;
    private SaveData _save = null!;
    private DropRun _run = new(1);
    private Rectangle _viewport;
    private float _time;
    private float _stateTime;
    private float _shake;
    private float _tilt;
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
        _graphics = new GraphicsDeviceManager(this)
        {
            SupportedOrientations = DisplayOrientation.Portrait,
#if ANDROID
            IsFullScreen = true,
#else
            PreferredBackBufferWidth = 540,
            PreferredBackBufferHeight = 960,
#endif
        };
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        Window.AllowUserResizing = true;
        Window.Title = "Drop Monkey";
    }

    /// <summary>The current screen.</summary>
    public Screen Screen { get; private set; } = Screen.Menu;

    /// <summary>When set, the game writes its icons and screenshots there and exits.</summary>
    public string? ExportDirectory { get; init; }

    internal Art Art => _art;

    internal Scenery Scenery => _scenery;

    /// <summary>Asks the game to go back one screen, from the Android Back button.</summary>
    public void RequestBackNavigation() => _backRequested = true;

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
        _input.Update(p => (p - _viewport.Location.ToVector2()) * W / _viewport.Width, IsActive);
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
            _popups[i] = (text, at - new Vector2(0, 90 * dt), color, life - dt);
            if (life <= 0)
            {
                _popups.RemoveAt(i);
            }
        }

        _shake = Math.Max(0, _shake - (dt * 2.5f));
        bool falling = Screen is Screen.Playing or Screen.Ready;
        _scenery.Depth = MathHelper.Lerp(_scenery.Depth, Screen == Screen.Menu ? 0 : _run.Depth, dt * 2);
        _scenery.Rush = Screen == Screen.Playing ? _run.Depth : 0;
        _scenery.Update(dt, Screen switch { Screen.Playing => _run.Speed, Screen.Paused => 0, Screen.Crashed => 60, _ => 160 });
        _sound.Ambience(falling, _run.Depth);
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
                else if (_input.TappedIn(Button(820)) || _input.KeyPressed(Keys.Enter) || _input.KeyPressed(Keys.Space))
                {
                    StartRun();
                }
                else if (_input.TappedIn(Button(950)))
                {
                    OpenScores();
                }
                else if (_input.TappedIn(Button(1075, 300, 80)))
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
                else if (_stateTime > 0.5f && (_input.Pressed || _input.KeyDown(Keys.Left) || _input.KeyDown(Keys.Right) ||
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
                _tilt = MathHelper.Lerp(_tilt, Math.Clamp(-_run.Velocity / 2200f, -0.5f, 0.5f), dt * 12);
                HandleEvents();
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
                if (back || _input.TappedIn(Button(1110, 250, 90, 505)))
                {
                    Go(Screen.Menu);
                }
                else if (_input.TappedIn(Button(980)) || _input.KeyPressed(Keys.Enter) || _input.KeyPressed(Keys.Space))
                {
                    StartRun();
                }
                else if (_input.TappedIn(Button(1110, 250, 90, 215)))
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

                if (back || _input.TappedIn(Button(1190, 300, 90)))
                {
                    Go(Screen.Menu);
                }
                else if (_scoreboard.Enabled && _input.TappedIn(new Rectangle(60, 1080, 600, 60)))
                {
                    BeginNameEntry();
                }

                _scroll = Math.Clamp(_scroll - (_input.Down ? _input.Delta.Y : 0) - (_input.Wheel * 60), 0, Math.Max(0, ((_scores?.Top.Count ?? 0) * 64) - 820));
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
            _run.TargetX = _run.MonkeyX + (keys * 1100 * dt * 4);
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
                    _scenery.Burst(new Vector2(e.X, DropRun.MonkeyY - 40), Color.White * 0.8f, 10, 260, -200);
                    break;
                case RunEventKind.Banana:
                case RunEventKind.GoldenBanana:
                    bool gold = e.Kind == RunEventKind.GoldenBanana;
                    _sound.Banana(_run.Combo);
                    _scenery.Burst(at, gold ? Art.Gold : Art.BananaYellow, gold ? 30 : 16, gold ? 520 : 380, 400);
                    _popups.Add(($"+{e.Points}" + (_run.Combo > 1 ? $"  x{_run.Combo}" : ""), at - new Vector2(0, 40), gold ? Art.Gold : Art.BananaYellow, 0.9f));
                    break;
                case RunEventKind.BananaMissed:
                    _popups.Add(("combo lost", new Vector2(W / 2f, 180), Color.White * 0.8f, 0.8f));
                    break;
                case RunEventKind.Crash:
                    _sound.Crash();
                    _shake = 1;
                    _scenery.Burst(at, new Color(120, 206, 92), 26, 600);
                    _scenery.Burst(at, Art.Fur, 12, 420);
                    break;
            }
        }
    }

    private void StartRun()
    {
        _run = new DropRun();
        _tilt = 0;
        _popups.Clear();
        Go(Screen.Ready);
    }

    private void FinishRun()
    {
        _newBest = _run.Score > _save.Best;
        _save.Best = Math.Max(_save.Best, _run.Score);
        SaveStore.Save(_save);
        _globalStatus = !_scoreboard.Enabled ? "" : _run.Score == 0 ? "Score a point to reach the world board" : "";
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
        _globalStatus = "Sending to the world board...";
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
            null => "World board unreachable - score kept locally",
            { Accepted: false } => "Score not accepted by the world board",
            { Rank: int rank } => $"World rank #{rank}",
            _ => $"Not in the world top 100 yet (best {result.Best})",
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
        if (_input.TappedIn(new Rectangle(110, 540, 500, 100)))
        {
            _ = ShowAndroidKeyboard();
        }
#endif

        if ((_input.TappedIn(Button(720)) || _input.KeyPressed(Keys.Enter)) && _nameDraft.Trim().Length > 0)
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

        if (key == Keys.Back && _nameDraft.Length > 0)
        {
            _nameDraft = _nameDraft[..^1];
        }
        else
        {
            _nameDraft = Sanitize(_nameDraft + c);
        }
    }

    /// <summary>Keeps letters, digits, spaces, dashes and underscores, up to 16 characters.</summary>
    /// <param name="name">Typed name.</param>
    /// <returns>The cleaned name.</returns>
    public static string Sanitize(string name) =>
        new string(name.Where(ch => char.IsAsciiLetterOrDigit(ch) || ch is ' ' or '-' or '_').Take(16).ToArray()).TrimStart();

    private void Go(Screen screen)
    {
        Screen = screen;
        _stateTime = 0;
    }

    private static Rectangle Button(int centerY, int width = 440, int height = 104, int centerX = W / 2) =>
        new(centerX - (width / 2), centerY - (height / 2), width, height);

    private void UpdateViewport()
    {
        Rectangle b = GraphicsDevice.PresentationParameters.Bounds;
        float scale = Math.Min(b.Width / (float)W, b.Height / (float)H);
        int w = (int)(W * scale), h = (int)(H * scale);
        _viewport = new Rectangle((b.Width - w) / 2, (b.Height - h) / 2, w, h);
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
        GraphicsDevice.Clear(new Color(8, 18, 36));
        _sb.Begin(samplerState: SamplerState.LinearClamp);
        _sb.Draw(_target, _viewport, Color.White);
        _sb.End();
        base.Draw(gameTime);
    }

    internal RenderTarget2D SceneTarget => _target;

    /// <summary>Sets up a screen with a simulated run, for exported screenshots.</summary>
    /// <param name="screen">Screen to show.</param>
    /// <param name="frames">Frames of autopilot play to simulate first.</param>
    internal void PrepareDemo(Screen screen, int frames)
    {
        _run = new DropRun(3);
        _save.Best = Math.Max(_save.Best, 12);
        for (int i = 0; i < frames && !_run.IsOver; i++)
        {
            Floor next = _run.Floors.First(f => f.Y + DropRun.FloorThickness > DropRun.MonkeyY - DropRun.HitHalfHeight);
            Banana? banana = _run.Bananas.FirstOrDefault(b => !b.Resolved && b.Y < next.Y);
            _run.TargetX = banana != null && next.Y - DropRun.MonkeyY > 160 ? banana.X : next.GapCenter;
            _run.Update(1 / 60f);
            _scenery.Update(1 / 60f, _run.Speed);
            if (screen == Screen.Playing)
            {
                HandleEvents();
            }
        }

        _popups.RemoveRange(0, Math.Max(0, _popups.Count - 1));
        _time = 2.4f;
        _stateTime = 2;
        _tilt = -0.2f;
        _newBest = screen == Screen.GameOver;
        _globalStatus = screen == Screen.GameOver ? "World rank #7" : "";
        _scenery.Depth = screen == Screen.Menu ? 0 : _run.Depth;
        _scenery.Rush = screen == Screen.Playing ? _run.Depth : 0;
        Screen = screen;
    }

    /// <summary>Draws the current screen into the 720x1280 scene target.</summary>
    internal void DrawScene()
    {
        GraphicsDevice.SetRenderTarget(_target);
        Vector2 shake = _shake > 0 ? new Vector2(MathF.Sin(_time * 90), MathF.Cos(_time * 77)) * 18 * _shake * _shake : Vector2.Zero;
        _sb.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: Matrix.CreateTranslation(shake.X, shake.Y, 0));
        _scenery.DrawBack(_sb, _art, _time);
        switch (Screen)
        {
            case Screen.Menu:
                DrawMenu();
                break;
            case Screen.Scores:
                DrawScores();
                break;
            default:
                DrawPlay();
                break;
        }

        if (_editingName)
        {
            DrawNameEntry();
        }

        _sb.End();
    }

    /// <summary>Draws floors, bananas, the monkey and effects for a run.</summary>
    internal void DrawWorld(DropRun run, float time, float tilt, bool dazed, float monkeyY)
    {
        foreach (Banana b in run.Bananas.Where(b => !b.Taken))
        {
            _art.Banana(_sb, new Vector2(b.X, b.Y), time, b.Golden, 1.25f);
        }

        foreach (Floor f in run.Floors)
        {
            _art.Floor(_sb, f, time);
        }

        _art.Halo(_sb, new Vector2(run.MonkeyX, monkeyY), 110, Color.White * 0.18f);
        _art.Monkey(_sb, new Vector2(run.MonkeyX, monkeyY), 1, tilt, time, dazed);
        _scenery.DrawFront(_sb, _art);
    }

    private void DrawPlay()
    {
        float monkeyY = Screen switch
        {
            Screen.Ready => MathHelper.Lerp(-120, DropRun.MonkeyY, Math.Min(1, _stateTime / 0.6f)),
            Screen.Crashed => DropRun.MonkeyY - (MathF.Sin(Math.Min(_stateTime, 1) * MathF.PI) * 80),
            _ => DropRun.MonkeyY,
        };
        float tilt = Screen == Screen.Crashed ? _tilt + (_stateTime * 7) : _tilt;
        DrawWorld(_run, _time, tilt, Screen is Screen.Crashed or Screen.GameOver, monkeyY);

        foreach ((string text, Vector2 at, Color color, float life) in _popups)
        {
            _art.Text(_sb, _art.Font, text, at, color * Math.Min(1, life * 3), 1.1f);
        }

        if (Screen != Screen.GameOver)
        {
            _art.Text(_sb, _art.Big, _run.Score.ToString(), new Vector2(W / 2f, 110), Color.White, 1.2f, 4);
            if (_run.Combo > 1)
            {
                _art.Text(_sb, _art.Font, $"BANANA COMBO x{_run.Combo}", new Vector2(W / 2f, 200), Art.BananaYellow, 0.9f);
            }
        }

        if (Screen == Screen.Ready)
        {
            float pulse = 1 + (MathF.Sin(_time * 6) * 0.05f);
            _art.Text(_sb, _art.Big, "GET READY", new Vector2(W / 2f, 640), Primary, pulse, 5);
            float hand = MathF.Sin(_time * 3) * 120;
            _art.Disc(_sb, new Vector2((W / 2f) + hand, 860), 34, Color.White * 0.9f);
            _art.Line(_sb, new Vector2((W / 2f) - 150, 930), new Vector2((W / 2f) + 150, 930), 6, Color.White * 0.6f);
            _art.Text(_sb, _art.Font, "Drag left and right to steer", new Vector2(W / 2f, 1000), Color.White);
            _art.Text(_sb, _art.Font, "Fall through the gaps - grab bananas", new Vector2(W / 2f, 1050), Color.White * 0.85f, 0.85f);
        }
        else if (Screen == Screen.Paused)
        {
            _art.Rect(_sb, 0, 0, W, H, Color.Black * 0.45f);
            _art.Text(_sb, _art.Big, "PAUSED", new Vector2(W / 2f, 600), Color.White);
            _art.Text(_sb, _art.Font, "Tap to continue", new Vector2(W / 2f, 700), Color.White * 0.9f);
        }
        else if (Screen == Screen.GameOver)
        {
            DrawGameOver();
        }
    }

    private void DrawGameOver()
    {
        float pop = Math.Min(1, _stateTime * 4);
        _art.Rect(_sb, 0, 0, W, H, Color.Black * 0.35f * pop);
        var panel = new Rectangle(70, 250, 580, 620);
        panel.Offset(0, (int)((1 - pop) * 300));
        _art.RoundedRect(_sb, new Rectangle(panel.X, panel.Y + 10, panel.Width, panel.Height), Color.Black * 0.25f, 40);
        _art.RoundedRect(_sb, panel, new Color(255, 250, 238), 40);
        int y = panel.Y;
        _art.Text(_sb, _art.Big, "GAME OVER", new Vector2(W / 2f, y + 80), new Color(240, 90, 70), 0.8f, 4);
        _art.Text(_sb, _art.Big, _run.Score.ToString(), new Vector2(W / 2f, y + 230), Primary, 1.6f, 5);
        if (_newBest)
        {
            _art.RoundedRect(_sb, new Rectangle((W / 2) - 120, y + 320, 240, 54), new Color(240, 90, 70), 27);
            _art.Text(_sb, _art.Font, "NEW BEST!", new Vector2(W / 2f, y + 347), Color.White, 0.9f, 0);
        }
        else
        {
            _art.Text(_sb, _art.Font, $"BEST  {_save.Best}", new Vector2(W / 2f, y + 347), Art.Ink, 1, 0);
        }

        _art.Text(_sb, _art.Font, $"Floors {_run.FloorsPassed}   -   Best combo x{_run.BestCombo}", new Vector2(W / 2f, y + 420), Art.Ink * 0.7f, 0.8f, 0);
        _art.Text(_sb, _art.Font, _globalStatus, new Vector2(W / 2f, y + 480), new Color(40, 110, 200), 0.75f, 0);
        DrawButton(Button(980), "PLAY AGAIN", Primary);
        DrawButton(Button(1110, 250, 90, 215), "SCORES", Secondary);
        DrawButton(Button(1110, 250, 90, 505), "MENU", Secondary);
    }

    private void DrawMenu()
    {
        float wobble = MathF.Sin(_time * 2) * 0.04f;
        _art.Text(_sb, _art.Big, "DROP", new Vector2(W / 2f, 210), Primary, 1.5f + wobble, 6);
        _art.Text(_sb, _art.Big, "MONKEY", new Vector2(W / 2f, 330), Color.White, 1.25f - wobble, 6);
        _art.Banana(_sb, new Vector2(170 + (MathF.Sin(_time) * 10), 520), _time, false, 1.2f);
        _art.Banana(_sb, new Vector2(560, 610 + (MathF.Cos(_time * 1.3f) * 12)), _time, true, 1);
        _art.Halo(_sb, new Vector2(W / 2f, 590), 200, Color.White * 0.25f);
        _art.Monkey(_sb, new Vector2(W / 2f, 590 + (MathF.Sin(_time * 2.2f) * 16)), 1.6f, MathF.Sin(_time * 1.5f) * 0.15f, _time);
        DrawButton(Button(820), "PLAY", Primary);
        DrawButton(Button(950), "SCORES", Secondary);
        DrawButton(Button(1075, 300, 80), _save.SoundOn ? "SOUND ON" : "SOUND OFF", Color.White * 0.6f);
        _art.Text(_sb, _art.Font, $"BEST {_save.Best}", new Vector2(W / 2f, 1190), Color.White, 0.9f);
    }

    private void DrawScores()
    {
        _art.Text(_sb, _art.Big, "WORLD TOP 100", new Vector2(W / 2f, 100), Primary, 0.75f, 4);
        var list = new Rectangle(40, 170, 640, 880);
        _art.RoundedRect(_sb, list, Color.Black * 0.25f, 30);
        string? message = !_scoreboard.Enabled ? "The world board is not set up in this build.\nYour best: " + _save.Best
            : _scoresTask != null ? "Loading..."
            : _scores == null ? "World board unreachable.\nCheck your connection."
            : _scores.Top.Count == 0 ? "No scores yet. Be the first!" : null;
        if (message != null)
        {
            _art.Text(_sb, _art.Font, message, new Vector2(W / 2f, 560), Color.White, 0.9f);
        }
        else
        {
            foreach (ScoreEntry entry in _scores!.Top)
            {
                float y = list.Y + 50 + ((entry.Rank - 1) * 64) - _scroll;
                if (y < list.Y + 10 || y > list.Bottom - 20)
                {
                    continue;
                }

                Color c = entry.Me ? Primary : entry.Rank <= 3 ? Color.White : Color.White * 0.85f;
                if (entry.Me)
                {
                    _art.RoundedRect(_sb, new Rectangle(list.X + 10, (int)y - 28, list.Width - 20, 56), Primary * 0.25f, 20);
                }

                _sb.DrawString(_art.Font, $"#{entry.Rank}", new Vector2(list.X + 30, y - 20), c, 0, Vector2.Zero, 0.8f, SpriteEffects.None, 0);
                _sb.DrawString(_art.Font, entry.Name, new Vector2(list.X + 140, y - 20), c, 0, Vector2.Zero, 0.8f, SpriteEffects.None, 0);
                string score = entry.Score.ToString();
                _sb.DrawString(_art.Font, score, new Vector2(list.Right - 30 - (_art.Font.MeasureString(score).X * 0.8f), y - 20), c, 0, Vector2.Zero, 0.8f, SpriteEffects.None, 0);
            }
        }

        if (_scoreboard.Enabled)
        {
            string who = string.IsNullOrEmpty(_save.Name) ? "Tap to choose your name" : $"Playing as {_save.Name}  (tap to change)";
            _art.Text(_sb, _art.Font, who, new Vector2(W / 2f, 1110), Color.White, 0.75f);
        }

        DrawButton(Button(1190, 300, 90), "BACK", Secondary);
    }

    private void DrawNameEntry()
    {
        _art.Rect(_sb, 0, 0, W, H, Color.Black * 0.6f);
        _art.RoundedRect(_sb, new Rectangle(80, 380, 560, 420), new Color(255, 250, 238), 40);
        _art.Text(_sb, _art.Big, "YOUR NAME", new Vector2(W / 2f, 450), Art.Ink, 0.6f, 0);
        _art.RoundedRect(_sb, new Rectangle(110, 540, 500, 100), Color.White, 20);
        string caret = _time % 1 < 0.5f ? "|" : " ";
        _art.Text(_sb, _art.Font, _nameDraft + caret, new Vector2(W / 2f, 590), Art.Ink, 1, 0);
#if ANDROID
        _art.Text(_sb, _art.Font, "Tap the box to type", new Vector2(W / 2f, 665), Art.Ink * 0.6f, 0.7f, 0);
#else
        _art.Text(_sb, _art.Font, "Type, then press Enter", new Vector2(W / 2f, 665), Art.Ink * 0.6f, 0.7f, 0);
#endif
        DrawButton(Button(720, 300, 80), "OK", Primary);
    }

    private void DrawButton(Rectangle r, string label, Color color)
    {
        bool pressed = _input.Down && r.Contains(_input.Position);
        if (pressed)
        {
            r.Offset(0, 4);
        }

        _art.RoundedRect(_sb, new Rectangle(r.X, r.Y + (pressed ? 4 : 10), r.Width, r.Height), Color.Black * 0.3f, r.Height / 2);
        _art.RoundedRect(_sb, r, color, r.Height / 2);
        _art.RoundedRect(_sb, new Rectangle(r.X + 12, r.Y + 8, r.Width - 24, r.Height / 3), Color.White * 0.25f, r.Height / 6);
        _art.Text(_sb, _art.Font, label, r.Center.ToVector2(), Art.Ink, 1, 0);
    }
}

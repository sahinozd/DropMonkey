namespace DropMonkey.Gameplay;

/// <summary>Something that happened during an update, for sound, particles and text.</summary>
public enum RunEventKind { FloorPassed, Banana, GoldenBanana, BananaMissed, Crash }

/// <summary>A gameplay event with the world position it happened at.</summary>
public readonly record struct RunEvent(RunEventKind Kind, float X, float Y, int Points);

/// <summary>A rising floor with one gap the monkey must fall through.</summary>
public sealed class Floor
{
    public float Y;
    public float GapCenter;
    public float GapWidth;
    public float DriftAmplitude;
    public float DriftPhase;
    public float BaseCenter;
    public bool Passed;

    public float GapLeft => GapCenter - (GapWidth / 2);
    public float GapRight => GapCenter + (GapWidth / 2);
    public bool Moves => DriftAmplitude > 0;
}

/// <summary>A rising banana. Golden bananas are rare and worth more.</summary>
public sealed class Banana
{
    public float X;
    public float Y;
    public bool Golden;
    public bool Taken;
    public bool Resolved;
}

/// <summary>
/// One fall, independent of rendering and input: the monkey stays at a fixed height while
/// floors and bananas rise towards it. Coordinates are in the 768x1280 virtual screen of the original game.
/// </summary>
public sealed class DropRun
{
    public const float Width = 768;
    public const float Height = 1280;
    public const float MonkeyY = 380;
    public const float HitHalfWidth = 32;
    public const float HitHalfHeight = 40;
    public const float FloorThickness = 67;
    public const float FloorSpacing = 540;
    public const float BaseSpeed = 360;
    public const float MaxSpeed = 1200;
    public const int MaxComboBonus = 5;

    private readonly Random _random;
    private readonly List<RunEvent> _events = [];

    /// <summary>Starts a new fall.</summary>
    /// <param name="seed">Random seed, so tests and demos can replay the same run.</param>
    public DropRun(int? seed = null)
    {
        _random = seed is int s ? new Random(s) : new Random();
        MonkeyX = TargetX = Width / 2;
        SpawnFloor(Height + 200);
    }

    public List<Floor> Floors { get; } = [];
    public List<Banana> Bananas { get; } = [];
    public IReadOnlyList<RunEvent> Events => _events;
    public float MonkeyX { get; private set; }
    public float TargetX { get; set; }
    public float Velocity { get; private set; }
    public int Score { get; private set; }
    public int FloorsPassed { get; private set; }
    public int Combo { get; private set; }
    public int BestCombo { get; private set; }
    public bool IsOver { get; private set; }
    public float Elapsed { get; private set; }

    /// <summary>Fall speed in virtual pixels per second; it grows with every floor passed.</summary>
    public float Speed => Math.Min(MaxSpeed, BaseSpeed + (FloorsPassed * 18));

    /// <summary>How deep the run is, from 0 at the start to 1 at maximum speed.</summary>
    public float Depth => (Speed - BaseSpeed) / (MaxSpeed - BaseSpeed);

    /// <summary>The gap width for the next floor: it narrows as the run goes on.</summary>
    /// <param name="floorsPassed">Floors passed so far.</param>
    /// <returns>Gap width in virtual pixels.</returns>
    public static float GapWidthFor(int floorsPassed) => Math.Max(150, 330 - (floorsPassed * 4));

    /// <summary>Advances the run.</summary>
    /// <param name="dt">Seconds since the last update.</param>
    public void Update(float dt)
    {
        _events.Clear();
        if (IsOver || dt <= 0)
        {
            return;
        }

        Elapsed += dt;
        TargetX = Math.Clamp(TargetX, HitHalfWidth, Width - HitHalfWidth);
        float previous = MonkeyX;
        MonkeyX += (TargetX - MonkeyX) * (1 - MathF.Exp(-20 * dt));
        Velocity = (MonkeyX - previous) / dt;

        float rise = Speed * dt;
        foreach (Floor floor in Floors)
        {
            floor.Y -= rise;
            if (floor.Moves)
            {
                floor.DriftPhase += dt * 1.6f;
                floor.GapCenter = floor.BaseCenter + (MathF.Sin(floor.DriftPhase) * floor.DriftAmplitude);
            }
        }

        foreach (Banana banana in Bananas)
        {
            banana.Y -= rise;
        }

        CheckBananas();
        CheckFloors();

        Floors.RemoveAll(f => f.Y < -200);
        Bananas.RemoveAll(b => b.Y < -200);
        if (Floors[^1].Y < Height + 100)
        {
            SpawnFloor(Floors[^1].Y + FloorSpacing);
        }
    }

    private void CheckFloors()
    {
        float top = MonkeyY - HitHalfHeight;
        float bottom = MonkeyY + HitHalfHeight;
        foreach (Floor floor in Floors)
        {
            bool overlapsVertically = bottom > floor.Y && top < floor.Y + FloorThickness;
            bool insideGap = MonkeyX - HitHalfWidth >= floor.GapLeft && MonkeyX + HitHalfWidth <= floor.GapRight;
            if (overlapsVertically && !insideGap)
            {
                IsOver = true;
                _events.Add(new RunEvent(RunEventKind.Crash, MonkeyX, MonkeyY + HitHalfHeight, 0));
                return;
            }

            if (!floor.Passed && floor.Y + FloorThickness < top)
            {
                floor.Passed = true;
                FloorsPassed++;
                Score++;
                _events.Add(new RunEvent(RunEventKind.FloorPassed, floor.GapCenter, floor.Y, 1));
            }
        }
    }

    private void CheckBananas()
    {
        foreach (Banana banana in Bananas.Where(b => !b.Resolved))
        {
            if (Math.Abs(banana.X - MonkeyX) < HitHalfWidth + 26 && Math.Abs(banana.Y - MonkeyY) < HitHalfHeight + 26)
            {
                banana.Taken = banana.Resolved = true;
                Combo++;
                BestCombo = Math.Max(BestCombo, Combo);
                int points = (banana.Golden ? 3 : 1) + Math.Min(Combo - 1, MaxComboBonus);
                Score += points;
                _events.Add(new RunEvent(banana.Golden ? RunEventKind.GoldenBanana : RunEventKind.Banana, banana.X, banana.Y, points));
            }
            else if (banana.Y < MonkeyY - HitHalfHeight - 30)
            {
                banana.Resolved = true;
                if (Combo > 0)
                {
                    _events.Add(new RunEvent(RunEventKind.BananaMissed, banana.X, banana.Y, 0));
                }

                Combo = 0;
            }
        }
    }

    private void SpawnFloor(float y)
    {
        int index = Floors.Count + FloorsPassed;
        float width = GapWidthFor(FloorsPassed + Floors.Count(f => !f.Passed));
        float amplitude = index >= 15 && _random.NextDouble() < Math.Min(0.6, 0.15 + (index * 0.01)) ? 60 + (_random.NextSingle() * 70) : 0;
        float margin = (width / 2) + amplitude + 10;
        float center = margin + (_random.NextSingle() * (Width - (2 * margin)));
        if (index < 4)
        {
            // Warm-up: the first gaps stay within easy reach of the previous one.
            float previous = Floors.Count > 0 ? Floors[^1].BaseCenter : Width / 2;
            center = Math.Clamp(center, previous - 160, previous + 160);
        }

        Floors.Add(new Floor
        {
            Y = y,
            GapWidth = width,
            GapCenter = center,
            BaseCenter = center,
            DriftAmplitude = amplitude,
            DriftPhase = _random.NextSingle() * MathF.Tau,
        });

        // A banana halfway to the next floor, away from the gap so it is a choice, not a freebie.
        if (_random.NextDouble() < 0.7)
        {
            Bananas.Add(new Banana
            {
                X = 50 + (_random.NextSingle() * (Width - 100)),
                Y = y + (FloorSpacing / 2),
                Golden = _random.NextDouble() < 0.08,
            });
        }
    }
}

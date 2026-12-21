namespace DropMonkey.Gameplay;

/// <summary>Something that happened during an update, for sound, particles and text.</summary>
public enum RunEventKind { FloorPassed, Banana, GoldenBanana, BananaMissed, Crash, PowerUp, ShieldBreak, NearMiss, ZoneReached }

/// <summary>Power-ups float between floors: a one-hit shield, a banana magnet and slow motion.</summary>
public enum PowerKind { Shield, Magnet, Slow }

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
    public int Zone;
    public bool Smashed;
    public float Clearance = float.MaxValue;

    public float GapLeft => GapCenter - (GapWidth / 2);
    public float GapRight => GapCenter + (GapWidth / 2);
    public bool Moves => DriftAmplitude > 0;
}

/// <summary>A rising power-up bubble.</summary>
public sealed class PowerUp
{
    public float X;
    public float Y;
    public PowerKind Kind;
    public bool Taken;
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
/// Taller screens show more of the fall above that screen (negative y), never more below it, so
/// every screen sees the same distance ahead.
/// </summary>
public sealed class DropRun
{
    public const float Width = 768;
    public const float Height = 1280;
    public const float MaxHeight = 1800;
    public const float CullY = -(MaxHeight - Height) - 200;
    public const float MonkeyY = 380;
    public const float HitHalfWidth = 32;
    public const float HitHalfHeight = 40;
    public const float FloorThickness = 67;
    public const float FloorSpacing = 540;
    public const float BaseSpeed = 360;
    public const float MaxSpeed = 1200;
    public const int MaxComboBonus = 5;
    public const int FloorsPerZone = 15;
    public const int LastZone = 3;
    public const float NearMissMargin = 16;
    public const float MagnetSeconds = 8;
    public const float SlowSeconds = 5;

    private readonly Random _random;
    private readonly List<RunEvent> _events = [];
    private int _lastPowerIndex = -10;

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
    public List<PowerUp> PowerUps { get; } = [];
    public bool Shielded { get; private set; }
    public float MagnetTime { get; private set; }
    public float SlowTime { get; private set; }

    /// <summary>The zone (floor style and theme) the monkey is falling through.</summary>
    public int Zone => Math.Min(LastZone, FloorsPassed / FloorsPerZone);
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
    public float Speed => Math.Min(MaxSpeed, BaseSpeed + (FloorsPassed * 12));

    /// <summary>How deep the run is, from 0 at the start to 1 at maximum speed.</summary>
    public float Depth => Math.Min(1, FloorsPassed / (float)(LastZone * FloorsPerZone));

    /// <summary>Slow motion: 55% speed, easing back to full speed over its last 1.5 seconds.</summary>
    public float TimeScale => SlowTime <= 0 ? 1 : SlowTime > 1.5f ? 0.55f : 1 - (0.45f * SlowTime / 1.5f);

    /// <summary>The gap width for the next floor: it narrows as the run goes on.</summary>
    /// <param name="floorsPassed">Floors passed so far.</param>
    /// <returns>Gap width in virtual pixels.</returns>
    public static float GapWidthFor(int floorsPassed) => Math.Max(150, 330 - (floorsPassed * 3));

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

        MagnetTime = Math.Max(0, MagnetTime - dt);
        SlowTime = Math.Max(0, SlowTime - dt);
        float rise = Speed * TimeScale * dt;
        foreach (Floor floor in Floors)
        {
            floor.Y -= rise;
            if (floor.Moves)
            {
                floor.DriftPhase += dt * 1.6f * TimeScale;
                floor.GapCenter = floor.BaseCenter + (MathF.Sin(floor.DriftPhase) * floor.DriftAmplitude);
            }
        }

        foreach (Banana banana in Bananas)
        {
            banana.Y -= rise;
            if (MagnetTime > 0 && !banana.Resolved && banana.Y > MonkeyY - 60 && banana.Y < MonkeyY + 520)
            {
                banana.X += (MonkeyX - banana.X) * (1 - MathF.Exp(-7 * dt));
            }
        }

        foreach (PowerUp power in PowerUps)
        {
            power.Y -= rise;
        }

        CheckBananas();
        CheckPowerUps();
        CheckFloors();

        Floors.RemoveAll(f => f.Y < CullY);
        Bananas.RemoveAll(b => b.Y < CullY);
        PowerUps.RemoveAll(p => p.Y < CullY || p.Taken);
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
            if (overlapsVertically && insideGap)
            {
                floor.Clearance = Math.Min(floor.Clearance, Math.Min(MonkeyX - HitHalfWidth - floor.GapLeft, floor.GapRight - MonkeyX - HitHalfWidth));
            }

            if (overlapsVertically && !insideGap && Shielded)
            {
                // The shield smashes a hole in the floor where the monkey hits it.
                Shielded = false;
                floor.Smashed = true;
                floor.DriftAmplitude = 0;
                floor.GapCenter = floor.BaseCenter = MonkeyX;
                floor.GapWidth = Math.Max(floor.GapWidth, (HitHalfWidth * 2) + 60);
                _events.Add(new RunEvent(RunEventKind.ShieldBreak, MonkeyX, floor.Y, 0));
                continue;
            }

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
                if (!floor.Smashed && floor.Clearance < NearMissMargin)
                {
                    Score += 2;
                    _events.Add(new RunEvent(RunEventKind.NearMiss, MonkeyX, MonkeyY, 2));
                }

                if (FloorsPassed % FloorsPerZone == 0 && FloorsPassed / FloorsPerZone <= LastZone)
                {
                    _events.Add(new RunEvent(RunEventKind.ZoneReached, Width / 2, MonkeyY, Zone));
                }
            }
        }
    }

    private void CheckPowerUps()
    {
        foreach (PowerUp power in PowerUps.Where(p => !p.Taken))
        {
            if (Math.Abs(power.X - MonkeyX) < HitHalfWidth + 34 && Math.Abs(power.Y - MonkeyY) < HitHalfHeight + 34)
            {
                power.Taken = true;
                switch (power.Kind)
                {
                    case PowerKind.Shield: Shielded = true; break;
                    case PowerKind.Magnet: MagnetTime = MagnetSeconds; break;
                    case PowerKind.Slow: SlowTime = SlowSeconds; break;
                }

                _events.Add(new RunEvent(RunEventKind.PowerUp, power.X, power.Y, (int)power.Kind));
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
            Zone = Math.Min(LastZone, index / FloorsPerZone),
            Y = y,
            GapWidth = width,
            GapCenter = center,
            BaseCenter = center,
            DriftAmplitude = amplitude,
            DriftPhase = _random.NextSingle() * MathF.Tau,
        });

        // One item per stretch between floors: about every tenth stretch (never closer than
        // seven apart) holds a power-up instead of a banana, so power-ups stay special.
        bool power = index >= 5 && index - _lastPowerIndex >= 7 && _random.NextDouble() < 0.3;
        if (power)
        {
            _lastPowerIndex = index;
            int roll = _random.Next(10);
            PowerKind kind = roll < 3 ? PowerKind.Shield : roll < 7 ? PowerKind.Magnet : PowerKind.Slow;
            if (kind == PowerKind.Shield && Shielded)
            {
                kind = PowerKind.Magnet;
            }

            PowerUps.Add(new PowerUp { X = 70 + (_random.NextSingle() * (Width - 140)), Y = y + (FloorSpacing / 2), Kind = kind });
        }

        // A banana halfway to the next floor, away from the gap so it is a choice, not a freebie.
        if (!power && _random.NextDouble() < 0.7)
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

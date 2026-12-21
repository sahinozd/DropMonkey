namespace DropMonkey.Gameplay;

/// <summary>Something that happened during an update, for sound, particles and text.</summary>
public enum RunEventKind
{
    FloorPassed, Banana, GoldenBanana, BananaMissed, Crash, PowerUp, ShieldBreak, NearMiss, ZoneReached,
    Bounce, Crumble, DiveBonus, FeverStart, FeverEnd, HazardSmash, CoconutDrop,
}

/// <summary>Power-ups float between floors: a one-hit shield, a banana magnet, slow motion,
/// a tiny monkey that fits narrow gaps and a rain of bananas.</summary>
public enum PowerKind { Shield, Magnet, Slow, Tiny, Rain }

/// <summary>
/// What a floor does. Plain floors have one still gap. Moving gaps slide from side to side;
/// stop-and-go gaps slide, then wait. Closing gaps narrow as the monkey comes near. Bouncy
/// floors throw the monkey back up once instead of ending the run. Two-gap floors have a
/// second, narrow gap with a golden banana under it. Cracked floors have a cracked panel that
/// crumbles when the monkey hits it: a way through, but it scores nothing and ends the combo.
/// </summary>
public enum FloorKind { Plain, Moving, StopGo, Closing, Bouncy, TwoGap, Cracked }

/// <summary>Hazards between the floors: a bird patrolling sideways and a coconut falling from above.</summary>
public enum HazardKind { Bird, Coconut }

/// <summary>A gameplay event with the world position it happened at.</summary>
public readonly record struct RunEvent(RunEventKind Kind, float X, float Y, int Points);

/// <summary>A rising floor with a gap the monkey must fall through, and sometimes a second opening.</summary>
public sealed class Floor
{
    public float Y;
    public float GapCenter;
    public float GapWidth;
    public float BaseWidth;
    public float DriftAmplitude;
    public float DriftPhase;
    public float BaseCenter;
    public bool Passed;
    public int Zone;
    public int Number;
    public FloorKind Kind;
    public float SideCenter;
    public float SideWidth;
    public bool Smashed;
    public bool Bounced;
    public bool Crumbled;
    public float? CoconutAim;
    public float Clearance = float.MaxValue;

    public float GapLeft => GapCenter - (GapWidth / 2);
    public float GapRight => GapCenter + (GapWidth / 2);
    public float SideLeft => SideCenter - (SideWidth / 2);
    public float SideRight => SideCenter + (SideWidth / 2);
    public bool Moves => DriftAmplitude > 0;

    /// <summary>True when the floor has a second opening: a narrow gap or a cracked panel.</summary>
    public bool HasSide => Kind is FloorKind.TwoGap or FloorKind.Cracked && !Smashed;
}

/// <summary>A rising power-up bubble.</summary>
public sealed class PowerUp
{
    public float X;
    public float Y;
    public PowerKind Kind;
    public bool Taken;
}

/// <summary>A rising banana. Golden bananas are rare and worth more. Bonus bananas (from banana
/// rain) never break the combo when missed.</summary>
public sealed class Banana
{
    public float X;
    public float Y;
    public bool Golden;
    public bool Bonus;
    public bool Taken;
    public bool Resolved;
}

/// <summary>A bird or coconut. Birds rise with the floors and fly side to side; coconuts fall
/// down the screen from above, faster than the monkey.</summary>
public sealed class Hazard
{
    public HazardKind Kind;
    public float X;
    public float Y;
    public float VX;
    public float VY;
    public bool Gone;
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
    public const float TinyHalfWidth = 20;
    public const float TinyHalfHeight = 26;
    public const float FloorThickness = 67;
    public const float FloorSpacing = 540;
    public const float BaseSpeed = 360;
    public const float MaxSpeed = 1200;
    public const int MaxComboBonus = 5;
    public const int FloorsPerZone = 15;
    public const int Zones = 4;
    public const int LastZone = Zones - 1;
    public const float NearMissMargin = 16;
    public const float MagnetSeconds = 8;
    public const float SlowSeconds = 5;
    public const float TinySeconds = 6;
    public const float RainSeconds = 6;
    public const float FeverSeconds = 6;
    public const int FeverCombo = 10;
    public const float DiveGear = 1.6f;
    public const float BrakeGear = 0.6f;
    public const float BrakeSeconds = 2;
    public const float BrakeRefillSeconds = 7;
    public const float BounceSeconds = 0.3f;
    public const float CoconutSpeed = 430;

    private readonly Random _random;
    private readonly List<RunEvent> _events = [];
    private int _lastPowerIndex = -10;
    private float _bounce;

    /// <summary>Starts a new fall.</summary>
    /// <param name="seed">Random seed, so tests, demos and the daily drop can replay the same run.</param>
    public DropRun(int? seed = null)
    {
        _random = seed is int s ? new Random(s) : new Random();
        MonkeyX = TargetX = Width / 2;
        SpawnFloor(Height + 200);
    }

    public List<Floor> Floors { get; } = [];
    public List<Banana> Bananas { get; } = [];
    public List<PowerUp> PowerUps { get; } = [];
    public List<Hazard> Hazards { get; } = [];
    public bool Shielded { get; private set; }
    public float MagnetTime { get; private set; }
    public float SlowTime { get; private set; }
    public float TinyTime { get; private set; }
    public float RainTime { get; private set; }
    public float FeverTime { get; private set; }

    /// <summary>Steering up or down: 1 dives (faster, a bonus point a floor), -1 brakes
    /// (slower, while the brake lasts), 0 falls normally. Set by input every frame.</summary>
    public float Throttle { get; set; }

    /// <summary>How much brake is left, from 0 to 1. It drains while braking and refills slowly.</summary>
    public float BrakeEnergy { get; private set; } = 1;

    /// <summary>The current speed multiplier from diving or braking; it eases towards its target.</summary>
    public float Gear { get; private set; } = 1;

    public bool Diving => Throttle > 0.5f;
    public bool Braking => Throttle < -0.5f && !BrakeSpent;

    /// <summary>True after the brake ran out, until it has refilled to a third.</summary>
    public bool BrakeSpent { get; private set; }
    public bool Fever => FeverTime > 0;
    public bool Tiny => TinyTime > 0;
    public float HalfWidth => Tiny ? TinyHalfWidth : HitHalfWidth;
    public float HalfHeight => Tiny ? TinyHalfHeight : HitHalfHeight;

    /// <summary>The zone number, counting up forever: after the last zone the four styles repeat.</summary>
    public int ZoneNumber => FloorsPassed / FloorsPerZone;

    /// <summary>The floor style and theme of the zone the monkey is falling through.</summary>
    public int Zone => ZoneNumber % Zones;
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

    // Counters for missions and stats.
    public int BananasTaken { get; private set; }
    public int GoldenTaken { get; private set; }
    public int NearMisses { get; private set; }
    public int PowerUpsTaken { get; private set; }
    public int Smashes { get; private set; }
    public int DiveFloors { get; private set; }
    public int Fevers { get; private set; }
    public int Bounces { get; private set; }

    /// <summary>Fall speed in virtual pixels per second; it grows with every floor passed.</summary>
    public float Speed => Math.Min(MaxSpeed, BaseSpeed + (FloorsPassed * 12));

    /// <summary>How fast the world actually rises: speed with slow motion, diving, braking and fever.</summary>
    public float Pace => Speed * TimeScale * Gear * (Fever ? 1.2f : 1);

    /// <summary>How deep the run is, from 0 at the start to 1 at maximum speed.</summary>
    public float Depth => Math.Min(1, FloorsPassed / (float)(LastZone * FloorsPerZone));

    /// <summary>Slow motion: 55% speed, easing back to full speed over its last 1.5 seconds.</summary>
    public float TimeScale => SlowTime <= 0 ? 1 : SlowTime > 1.5f ? 0.55f : 1 - (0.45f * SlowTime / 1.5f);

    /// <summary>How full the fever bar is: the combo towards the next fever, or the fever time left.</summary>
    public float FeverCharge => Fever ? FeverTime / FeverSeconds : (Combo % FeverCombo) / (float)FeverCombo;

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
        TargetX = Math.Clamp(TargetX, HalfWidth, Width - HalfWidth);
        float previous = MonkeyX;
        MonkeyX += (TargetX - MonkeyX) * (1 - MathF.Exp(-20 * dt));
        Velocity = (MonkeyX - previous) / dt;

        MagnetTime = Math.Max(0, MagnetTime - dt);
        SlowTime = Math.Max(0, SlowTime - dt);
        TinyTime = Math.Max(0, TinyTime - dt);
        RainTime = Math.Max(0, RainTime - dt);
        if (Fever)
        {
            FeverTime = Math.Max(0, FeverTime - dt);
            if (!Fever)
            {
                _events.Add(new RunEvent(RunEventKind.FeverEnd, MonkeyX, MonkeyY, 0));
            }
        }

        BrakeEnergy = Braking ? Math.Max(0, BrakeEnergy - (dt / BrakeSeconds)) : Math.Min(1, BrakeEnergy + (dt / BrakeRefillSeconds));
        BrakeSpent = BrakeEnergy <= 0 || (BrakeSpent && BrakeEnergy < 0.34f);
        float gear = Diving ? DiveGear : Braking ? BrakeGear : 1;
        Gear += (gear - Gear) * (1 - MathF.Exp(-8 * dt));

        // A bounce throws the world back down for a moment: the monkey pops up off the floor.
        float rise = Pace * dt;
        if (_bounce > 0)
        {
            rise = -1000 * (_bounce / BounceSeconds) * dt;
            _bounce = Math.Max(0, _bounce - dt);
        }

        foreach (Floor floor in Floors)
        {
            floor.Y -= rise;
            if (floor.Smashed)
            {
                continue;
            }

            if (floor.Moves)
            {
                floor.DriftPhase += dt * 1.6f * TimeScale;
                floor.GapCenter = floor.BaseCenter + (floor.DriftAmplitude * (floor.Kind == FloorKind.StopGo ? StopGo(floor.DriftPhase) : MathF.Sin(floor.DriftPhase)));
            }

            if (floor.Kind == FloorKind.Closing)
            {
                floor.GapWidth = (floor.BaseWidth * 0.85f) + (170 * Math.Clamp((floor.Y - MonkeyY) / 700, 0, 1));
            }

            if (floor.CoconutAim is float aim && floor.Y < Height)
            {
                // Aimed where the monkey is now, so it has to move out of the way.
                floor.CoconutAim = null;
                float x = Math.Clamp(MonkeyX + aim, 40, Width - 40);
                Hazards.Add(new Hazard { Kind = HazardKind.Coconut, X = x, Y = CullY + 60, VY = CoconutSpeed });
                _events.Add(new RunEvent(RunEventKind.CoconutDrop, x, CullY + 60, 0));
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

        foreach (Hazard hazard in Hazards)
        {
            if (hazard.Kind == HazardKind.Bird)
            {
                hazard.Y -= rise;
                hazard.X += hazard.VX * dt * TimeScale;
                if ((hazard.X < 50 && hazard.VX < 0) || (hazard.X > Width - 50 && hazard.VX > 0))
                {
                    hazard.VX = -hazard.VX;
                }
            }
            else
            {
                hazard.Y += hazard.VY * dt * TimeScale;
            }
        }

        CheckBananas();
        CheckPowerUps();
        CheckHazards();
        CheckFloors();

        Floors.RemoveAll(f => f.Y < CullY);
        Bananas.RemoveAll(b => b.Y < CullY);
        PowerUps.RemoveAll(p => p.Y < CullY || p.Taken);
        Hazards.RemoveAll(h => h.Gone || h.Y < CullY || h.Y > Height + 200);
        if (Floors[^1].Y < Height + 100)
        {
            SpawnFloor(Floors[^1].Y + FloorSpacing);
        }
    }

    // Stop-and-go drift: each half swing slides across in the first 55% of the time, then waits.
    private static float StopGo(float phase)
    {
        float k = phase / MathF.PI;
        float n = MathF.Floor(k);
        float t = Math.Clamp((k - n) / 0.55f, 0, 1);
        float eased = t * t * (3 - (2 * t));
        return MathF.Sin(((n + eased) * MathF.PI) - (MathF.PI / 2));
    }

    private void CheckFloors()
    {
        float half = HalfWidth;
        float top = MonkeyY - HalfHeight;
        float bottom = MonkeyY + HalfHeight;
        foreach (Floor floor in Floors)
        {
            bool overlapsVertically = bottom > floor.Y && top < floor.Y + FloorThickness;
            bool insideGap = MonkeyX - half >= floor.GapLeft && MonkeyX + half <= floor.GapRight;
            bool insideSide = floor.HasSide && MonkeyX - half >= floor.SideLeft && MonkeyX + half <= floor.SideRight;
            if (overlapsVertically && insideGap)
            {
                floor.Clearance = Math.Min(floor.Clearance, Math.Min(MonkeyX - half - floor.GapLeft, floor.GapRight - MonkeyX - half));
            }

            if (overlapsVertically && insideSide && floor.Kind == FloorKind.Cracked && !floor.Crumbled)
            {
                floor.Crumbled = true;
                Combo = 0;
                _events.Add(new RunEvent(RunEventKind.Crumble, floor.SideCenter, floor.Y, 0));
            }

            if (floor.Bounced && _bounce > 0)
            {
                continue;
            }

            if (overlapsVertically && !insideGap && !insideSide)
            {
                if (Fever || Shielded)
                {
                    // The shield (or banana fever) smashes a hole in the floor where the monkey hits it.
                    Shielded &= Fever;
                    floor.Smashed = true;
                    floor.DriftAmplitude = 0;
                    floor.GapCenter = floor.BaseCenter = MonkeyX;
                    floor.GapWidth = Math.Max(floor.GapWidth, (HitHalfWidth * 2) + 60);
                    Smashes++;
                    _events.Add(new RunEvent(RunEventKind.ShieldBreak, MonkeyX, floor.Y, Fever ? 1 : 0));
                    continue;
                }

                if (floor.Kind == FloorKind.Bouncy && !floor.Bounced)
                {
                    floor.Bounced = true;
                    _bounce = BounceSeconds;
                    Bounces++;
                    if (Combo > 0)
                    {
                        _events.Add(new RunEvent(RunEventKind.BananaMissed, MonkeyX, MonkeyY, 0));
                    }

                    Combo = 0;
                    _events.Add(new RunEvent(RunEventKind.Bounce, MonkeyX, floor.Y, 0));
                    continue;
                }

                IsOver = true;
                _events.Add(new RunEvent(RunEventKind.Crash, MonkeyX, MonkeyY + HalfHeight, 0));
                return;
            }

            if (!floor.Passed && floor.Y + FloorThickness < top)
            {
                floor.Passed = true;
                FloorsPassed++;
                int points = floor.Crumbled ? 0 : Fever ? 2 : 1;
                Score += points;
                _events.Add(new RunEvent(RunEventKind.FloorPassed, floor.GapCenter, floor.Y, points));
                if (!floor.Smashed && !floor.Crumbled && floor.Clearance < NearMissMargin)
                {
                    Score += 2;
                    NearMisses++;
                    _events.Add(new RunEvent(RunEventKind.NearMiss, MonkeyX, MonkeyY, 2));
                }

                if (Gear > 1.3f && !floor.Crumbled)
                {
                    Score++;
                    DiveFloors++;
                    _events.Add(new RunEvent(RunEventKind.DiveBonus, MonkeyX, MonkeyY, 1));
                }

                if (FloorsPassed % FloorsPerZone == 0)
                {
                    _events.Add(new RunEvent(RunEventKind.ZoneReached, Width / 2, MonkeyY, ZoneNumber));
                }
            }
        }
    }

    private void CheckPowerUps()
    {
        foreach (PowerUp power in PowerUps.Where(p => !p.Taken))
        {
            if (Math.Abs(power.X - MonkeyX) < HalfWidth + 34 && Math.Abs(power.Y - MonkeyY) < HalfHeight + 34)
            {
                power.Taken = true;
                PowerUpsTaken++;
                switch (power.Kind)
                {
                    case PowerKind.Shield: Shielded = true; break;
                    case PowerKind.Magnet: MagnetTime = MagnetSeconds; break;
                    case PowerKind.Slow: SlowTime = SlowSeconds; break;
                    case PowerKind.Tiny: TinyTime = TinySeconds; break;
                    case PowerKind.Rain:
                        RainTime = RainSeconds;
                        foreach (Floor floor in Floors.Where(f => f.Y > MonkeyY + 100))
                        {
                            AddBananaLine(floor.Y - (FloorSpacing / 2));
                        }

                        break;
                }

                _events.Add(new RunEvent(RunEventKind.PowerUp, power.X, power.Y, (int)power.Kind));
            }
        }
    }

    private void CheckHazards()
    {
        foreach (Hazard hazard in Hazards.Where(h => !h.Gone))
        {
            (float hw, float hh) = hazard.Kind == HazardKind.Bird ? (34f, 22f) : (28f, 28f);
            if (Math.Abs(hazard.X - MonkeyX) < HalfWidth + hw && Math.Abs(hazard.Y - MonkeyY) < HalfHeight + hh)
            {
                if (Fever || Shielded)
                {
                    Shielded &= Fever;
                    hazard.Gone = true;
                    _events.Add(new RunEvent(RunEventKind.HazardSmash, hazard.X, hazard.Y, (int)hazard.Kind));
                    continue;
                }

                IsOver = true;
                _events.Add(new RunEvent(RunEventKind.Crash, MonkeyX, MonkeyY, 0));
                return;
            }
        }
    }

    private void CheckBananas()
    {
        foreach (Banana banana in Bananas.Where(b => !b.Resolved))
        {
            if (Math.Abs(banana.X - MonkeyX) < HalfWidth + 26 && Math.Abs(banana.Y - MonkeyY) < HalfHeight + 26)
            {
                banana.Taken = banana.Resolved = true;
                Combo++;
                BananasTaken++;
                GoldenTaken += banana.Golden ? 1 : 0;
                BestCombo = Math.Max(BestCombo, Combo);
                int points = (banana.Golden ? 3 : 1) + Math.Min(Combo - 1, MaxComboBonus);
                points *= Fever ? 2 : 1;
                Score += points;
                _events.Add(new RunEvent(banana.Golden ? RunEventKind.GoldenBanana : RunEventKind.Banana, banana.X, banana.Y, points));
                if (!Fever && Combo % FeverCombo == 0)
                {
                    FeverTime = FeverSeconds;
                    Fevers++;
                    _events.Add(new RunEvent(RunEventKind.FeverStart, MonkeyX, MonkeyY, 0));
                }
            }
            else if (banana.Y < MonkeyY - HalfHeight - 30)
            {
                banana.Resolved = true;
                if (banana.Bonus)
                {
                    continue;
                }

                if (Combo > 0)
                {
                    _events.Add(new RunEvent(RunEventKind.BananaMissed, banana.X, banana.Y, 0));
                }

                Combo = 0;
            }
        }
    }

    // A diagonal line of five bonus bananas across a stretch, for banana rain.
    private void AddBananaLine(float y)
    {
        float center = 170 + (_random.NextSingle() * (Width - 340));
        float slant = _random.Next(2) == 0 ? -1 : 1;
        for (int i = -2; i <= 2; i++)
        {
            Bananas.Add(new Banana { X = center + (i * 60 * slant), Y = y + (i * 45), Bonus = true });
        }
    }

    // Picks the floor type for a floor: plain floors only during the warm-up, then more and
    // more kinds as the run goes on, never more than 70% special floors.
    private FloorKind PickKind(int index)
    {
        if (index < 4)
        {
            return FloorKind.Plain;
        }

        (FloorKind Kind, int From, double Weight)[] table =
        [
            (FloorKind.Bouncy, 8, 0.10),
            (FloorKind.TwoGap, 12, 0.12),
            (FloorKind.Moving, 15, Math.Min(0.3, 0.1 + (index * 0.006))),
            (FloorKind.StopGo, 22, 0.10),
            (FloorKind.Cracked, 30, 0.10),
            (FloorKind.Closing, 40, 0.12),
        ];
        double total = table.Where(t => index >= t.From).Sum(t => t.Weight);
        double scale = total > 0.7 ? 0.7 / total : 1;
        double roll = _random.NextDouble();
        foreach ((FloorKind kind, int from, double weight) in table)
        {
            if (index < from)
            {
                continue;
            }

            roll -= weight * scale;
            if (roll < 0)
            {
                return kind;
            }
        }

        return FloorKind.Plain;
    }

    private void SpawnFloor(float y)
    {
        int index = Floors.Count + FloorsPassed;
        float width = GapWidthFor(FloorsPassed + Floors.Count(f => !f.Passed));
        FloorKind kind = PickKind(index);
        float amplitude = kind == FloorKind.Moving ? 60 + (_random.NextSingle() * 70)
            : kind == FloorKind.StopGo ? 90 + (_random.NextSingle() * 80) : 0;
        float margin = (width / 2) + amplitude + 10;
        float center = margin + (_random.NextSingle() * (Width - (2 * margin)));
        if (index < 4)
        {
            // Warm-up: the first gaps stay within easy reach of the previous one.
            float previous = Floors.Count > 0 ? Floors[^1].BaseCenter : Width / 2;
            center = Math.Clamp(center, previous - 160, previous + 160);
        }

        var floor = new Floor
        {
            Zone = index / FloorsPerZone % Zones,
            Number = index + 1,
            Kind = kind,
            Y = y,
            GapWidth = width,
            BaseWidth = width,
            GapCenter = center,
            BaseCenter = center,
            DriftAmplitude = amplitude,
            DriftPhase = _random.NextSingle() * MathF.Tau,
        };

        if (kind is FloorKind.TwoGap or FloorKind.Cracked)
        {
            // The second opening goes on the roomier side, with solid floor in between.
            float sideWidth = kind == FloorKind.TwoGap ? Math.Max(100, width * 0.62f) : width + 30;
            float leftRoom = center - (width / 2) - 80 - 10;
            float rightRoom = Width - 10 - (center + (width / 2) + 80);
            bool left = leftRoom > rightRoom;
            float room = left ? leftRoom : rightRoom;
            if (room < sideWidth)
            {
                floor.Kind = kind = FloorKind.Plain;
            }
            else
            {
                float offset = (sideWidth / 2) + (_random.NextSingle() * (room - sideWidth));
                floor.SideWidth = sideWidth;
                floor.SideCenter = left ? 10 + offset : Width - 10 - offset;
            }
        }

        Floors.Add(floor);

        if (kind == FloorKind.TwoGap)
        {
            // The reward for the narrow gap: a golden banana right under it.
            Bananas.Add(new Banana { X = floor.SideCenter, Y = y + FloorThickness + 100, Golden = true });
            return;
        }

        if (RainTime > 0)
        {
            AddBananaLine(y + (FloorSpacing / 2));
            return;
        }

        // Hazards start once the player knows the floors: birds from floor 25, coconuts from 35.
        if (index >= 35 && _random.NextDouble() < 0.12)
        {
            floor.CoconutAim = (_random.NextSingle() - 0.5f) * 80;
        }

        if (index >= 25 && _random.NextDouble() < Math.Min(0.25, 0.08 + ((index - 25) * 0.004)))
        {
            bool fromLeft = _random.Next(2) == 0;
            float speed = 150 + (_random.NextSingle() * 90) + Math.Min(120, index);
            Hazards.Add(new Hazard
            {
                Kind = HazardKind.Bird,
                X = 80 + (_random.NextSingle() * (Width - 160)),
                Y = y + (FloorSpacing / 2),
                VX = fromLeft ? speed : -speed,
            });
            return;
        }

        // One item per stretch between floors: about every tenth stretch (never closer than
        // seven apart) holds a power-up instead of a banana, so power-ups stay special.
        bool power = index >= 5 && index - _lastPowerIndex >= 7 && _random.NextDouble() < 0.3;
        if (power)
        {
            _lastPowerIndex = index;
            int roll = _random.Next(20);
            PowerKind powerKind = roll < 4 ? PowerKind.Shield : roll < 9 ? PowerKind.Magnet : roll < 13 ? PowerKind.Slow : roll < 16 ? PowerKind.Tiny : PowerKind.Rain;
            if (powerKind == PowerKind.Shield && Shielded)
            {
                powerKind = PowerKind.Magnet;
            }

            PowerUps.Add(new PowerUp { X = 70 + (_random.NextSingle() * (Width - 140)), Y = y + (FloorSpacing / 2), Kind = powerKind });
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

using Catomania.Models;

namespace Catomania.Simulation;

/// <summary>
/// Simulates the animal: it walks and runs towards the cursor, stops nearby, idles and falls asleep
/// when the cursor does not move for a while. While chasing is paused it plays a random trick from time
/// to time: a short walk, looking around, a hop, a spin, a wiggle and so on. Some animals now and then hunt the cursor
/// instead of just following it: run, slow down to a sneak, stop, hunt and jump on it, see <see cref="PounceOptions" />.
/// The class is pure logic and knows nothing about windows and timers, so it can be unit tested.
/// </summary>
public sealed class AnimalSimulator
{
    /// <summary>
    /// Number of hops in the <see cref="AnimalTrick.BunnyHops" /> trick, half of them out and half back.
    /// </summary>
    public const int BunnyHopCount = 6;

    /// <summary>
    /// Number of jumps in place in the <see cref="AnimalTrick.Happy" /> trick.
    /// </summary>
    public const int HappyJumpCount = 3;

    /// <summary>
    /// Fraction of a hop spent crouching before the take-off and, the same, after the landing.
    /// </summary>
    public const double HopCrouchFraction = 0.2;

    private const double TwoPi = Math.PI * 2;

    // The phase wraps every two cycles, so motions at half of the phase rate stay continuous.
    private const double PhasePeriod = TwoPi * 2;
    private const double IdlePhaseRate = 2.6;
    private const double WalkPhaseRate = 9;
    private const double RunPhaseRate = 15;
    private const double SleepPhaseRate = 1.3;
    private const double DraggedPhaseRate = 3.5;

    private const double LookAroundGlanceSeconds = 0.6;
    private const int LookAroundGlances = 5;
    private const double HopDurationSeconds = 0.8;
    private const double SpeakDurationSeconds = 2;
    private const double WiggleDurationSeconds = 1.6;
    private const double ShakeDurationSeconds = 0.9;
    private const double SpinDurationSeconds = 0.9;
    private const double BunnyHopDurationSeconds = 0.55;
    private const double HappyJumpDurationSeconds = 0.7;

    // Zoomies are walk legs run at full speed, longer and with shorter rests.
    private const double ZoomiesDistanceFactor = 3;
    private const double ZoomiesRestSeconds = 0.25;
    private const double TrickWalkRestSeconds = 0.6;
    private const int TrickWalkMinLegs = 2;
    private const int TrickWalkMaxLegs = 3;

    // Used for the trick walk distance when the sprite size is not known.
    private const double DefaultSpriteSize = 100;

    // The pouncing animal stops and waits for the cursor to stay still this long before it hunts it.
    private const double PounceWaitSeconds = 0.3;

    // How far the cursor may be from the stop point, in pixels, for the animal to be standing at it.
    private const double PounceStopTolerance = 1;

    // How long the animal sits on the top frame of the window during the perch trick.
    private const double PerchSeconds = 3;

    private readonly AnimalSimulatorOptions _options;
    private readonly Random _random;

    private ScreenPoint _cursorPosition;
    private double _cursorIdleTime;
    private double _blinkCooldown;
    private double _blinkTimeLeft;
    private double _trickCooldown;
    private double _trickTime;
    private bool _trickFacingRight;
    private TrickWalkStep _trickWalkStep;
    private int _trickWalkLegsLeft;
    private ScreenPoint _trickWalkOrigin;
    private ScreenPoint _trickWalkTarget;
    private PounceStep _pounceStep;
    private bool _pounceFacingRight;
    private ScreenPoint _pounceFrom;
    private ScreenPoint _pounceTo;
    private PerchStep _perchStep;
    private double _perchOutDistance;
    private double _perchBackDistance;

    /// <summary>
    /// Initializes a new instance of the <see cref="AnimalSimulator" /> class.
    /// </summary>
    /// <param name="options">Simulation options, default options are used when not set.</param>
    /// <param name="random">Random generator used for blinks and tricks, pass a seeded one for deterministic tests.</param>
    public AnimalSimulator(AnimalSimulatorOptions? options = null, Random? random = null)
    {
        _options = options ?? new AnimalSimulatorOptions();
        _random = random ?? new Random();
        _blinkCooldown = GetNextBlinkInterval();
        _trickCooldown = GetNextTrickInterval();
    }

    private enum TrickWalkStep
    {
        Out,
        Rest,
        Back,
    }

    private enum PounceStep
    {
        None,

        // Runs, sneaks and stops a leap away from the cursor.
        Approach,

        // Plays the hunting trick and jumps on the cursor.
        Hunt,
    }

    private enum PerchStep
    {
        None,

        // Flies to the top frame of the nearest window.
        FlyOut,

        // Sits on the frame.
        Perch,

        // Flies back home.
        FlyBack,
    }

    /// <summary>
    /// Gets the simulation options.
    /// </summary>
    public AnimalSimulatorOptions Options => _options;

    /// <summary>
    /// Gets the animal center position in physical screen pixels.
    /// </summary>
    public ScreenPoint Position { get; private set; }

    /// <summary>
    /// Gets the current velocity in physical screen pixels per second.
    /// </summary>
    public ScreenPoint Velocity { get; private set; }

    /// <summary>
    /// Gets the current animation state.
    /// </summary>
    public AnimalAnimationState State { get; private set; } = AnimalAnimationState.Idle;

    /// <summary>
    /// Gets the zero-based index of the sleeping animation selected for the current sleep session.
    /// </summary>
    public int SleepAnimation { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the animal looks to the right.
    /// </summary>
    public bool FacingRight { get; private set; } = true;

    /// <summary>
    /// Gets the animation phase in radians, wraps at 4π. While walking and running a full 2π cycle
    /// is one stride.
    /// </summary>
    public double Phase { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the animal has closed its eyes for a blink.
    /// </summary>
    public bool IsBlinking { get; private set; }

    /// <summary>
    /// Gets the trick that is playing.
    /// </summary>
    public AnimalTrick Trick { get; private set; }

    /// <summary>
    /// Gets the progress of the trick from 0 to 1, it is always 0 for the walk.
    /// </summary>
    public double TrickProgress { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the animal is on a pounce chase: it sneaks up on the cursor, hunts it and jumps
    /// on it, see <see cref="AnimalSimulatorOptions.Pounce" />.
    /// </summary>
    public bool IsPouncing => _pounceStep != PounceStep.None;

    /// <summary>
    /// Gets the number of seconds the cursor has not been moving.
    /// </summary>
    public double CursorIdleTime => _cursorIdleTime;

    /// <summary>
    /// Move the animal to the position without any transition, keeps the velocity zero.
    /// </summary>
    /// <param name="position">New position.</param>
    public void Teleport(ScreenPoint position)
    {
        Position = position;
        Velocity = ScreenPoint.Zero;
    }

    /// <summary>
    /// Advance the simulation.
    /// </summary>
    /// <param name="deltaSeconds">Elapsed time in seconds.</param>
    /// <param name="input">Simulation input.</param>
    public void Update(double deltaSeconds, in AnimalInput input)
    {
        if (deltaSeconds <= 0)
        {
            return;
        }

        deltaSeconds = Math.Min(deltaSeconds, _options.MaxDeltaSeconds);

        if (input.IsDragging)
        {
            CancelPounce();
            StopTrick();
            State = AnimalAnimationState.Dragged;
            Velocity = ScreenPoint.Zero;
            IsBlinking = false;
            _cursorPosition = input.CursorPosition;
            _cursorIdleTime = 0;
            Phase = WrapPhase(Phase + (deltaSeconds * DraggedPhaseRate));
            return;
        }

        TrackCursorActivity(input.CursorPosition, deltaSeconds);

        // The animal does not chase the paused cursor, and another animal may have been chosen in the middle of a pounce.
        var pounce = input.IsPaused ? null : _options.Pounce;
        if (pounce == null || (_pounceStep == PounceStep.Hunt && Trick != pounce.Trick))
        {
            CancelPounce();
        }

        if (_pounceStep == PounceStep.Hunt && pounce != null)
        {
            UpdatePounceHunt(deltaSeconds, input, pounce);
            return;
        }

        if (!input.IsPaused)
        {
            StopTrick();
        }
        else if (Trick != AnimalTrick.None || TryStartTrick(deltaSeconds, input))
        {
            UpdateTrick(deltaSeconds, input);
            return;
        }

        // Stop a full sprite away from the cursor so even the transparent corners of its window
        // cannot cover the cursor. The cursor may be outside of the bounds (the taskbar, the screen
        // edge), so chase the closest reachable point instead of walking in place at the edge.
        var catchRadius = Math.Max(_options.CatchRadius, input.SpriteSize - 48);
        var toCursor = input.CursorPosition - Position;
        var cursorDistance = toCursor.Length;
        var target = input.IsPaused || cursorDistance <= catchRadius
            ? Position
            : input.Bounds.Clamp(input.CursorPosition - (toCursor.Normalized() * catchRadius));
        var toTarget = target - Position;
        var distance = toTarget.Length;
        var (state, targetSpeed) = GetTargetMotion(cursorDistance, distance, catchRadius, input);

        // A chase that starts may turn into a pounce chase.
        if (pounce != null
            && _pounceStep == PounceStep.None
            && state is AnimalAnimationState.Walk or AnimalAnimationState.Run
            && State is not (AnimalAnimationState.Walk or AnimalAnimationState.Run)
            && _options.TrickDurations.GetValueOrDefault(pounce.Trick) > 0
            && _random.NextDouble() < pounce.Chance)
        {
            _pounceStep = PounceStep.Approach;
            _pounceFacingRight = input.CursorPosition.X >= Position.X;
        }

        var isPounceStop = false;
        if (_pounceStep == PounceStep.Approach && pounce != null)
        {
            (target, state, targetSpeed, isPounceStop) = GetPounceApproach(pounce, cursorDistance, input);
            toTarget = target - Position;
            distance = toTarget.Length;
        }

        // Do not move faster than needed to reach the target, it prevents jumping over it.
        var speed = Math.Min(targetSpeed, distance / deltaSeconds);
        var desired = distance < 1e-6 ? ScreenPoint.Zero : toTarget.Normalized() * speed;
        var smoothing = 1 - Math.Exp(-_options.Responsiveness * deltaSeconds);
        Velocity += (desired - Velocity) * smoothing;
        if (targetSpeed <= 0 && (Velocity.Length < _options.StopSpeed || distance < 1e-6))
        {
            Velocity = ScreenPoint.Zero;
        }

        var previousPosition = Position;
        var movement = Velocity * deltaSeconds;
        var passedTarget = distance >= 1e-6
            && (movement.X * toTarget.X) + (movement.Y * toTarget.Y) >= distance * distance;
        Position = passedTarget ? target : Position + movement;
        Position = input.Bounds.Clamp(Position);
        if (passedTarget)
        {
            Velocity = ScreenPoint.Zero;
        }
        if (input.IsPaused && state == AnimalAnimationState.Idle)
        {
            FacingRight = input.CursorPosition.X >= Position.X;
        }
        else if (Math.Abs(Velocity.X) > _options.FacingThreshold)
        {
            FacingRight = Velocity.X > 0;
        }

        if (state == AnimalAnimationState.Sleep && State != AnimalAnimationState.Sleep)
        {
            SleepAnimation = _random.Next(Math.Max(1, _options.SleepAnimationCount));
        }

        State = state;
        Phase = WrapPhase(Phase + GetPhaseDelta(state, (Position - previousPosition).Length, deltaSeconds, input));
        UpdateBlink(deltaSeconds, state);

        // Stopped a leap away from the cursor, waits for it to stay still and starts hunting it.
        if (isPounceStop && pounce != null && Velocity == ScreenPoint.Zero && _cursorIdleTime >= PounceWaitSeconds)
        {
            StartPounceHunt(pounce);
        }
    }

    /// <summary>
    /// Create a render state snapshot for the current frame.
    /// </summary>
    /// <returns>Render state.</returns>
    public AnimalRenderState CreateRenderState() =>
        new(State, FacingRight, Phase, IsBlinking, Trick, TrickProgress, SleepAnimation);

    /// <summary>
    /// Start the trick at once.
    /// </summary>
    /// <param name="trick">Trick to play.</param>
    /// <param name="input">Simulation input.</param>
    public void StartTrick(AnimalTrick trick, in AnimalInput input)
    {
        if (trick == AnimalTrick.None)
        {
            StopTrick();
            return;
        }

        var perchTarget = ScreenPoint.Zero;
        if (trick == AnimalTrick.ParrotPerch && !TryGetPerchTarget(input, out perchTarget))
        {
            // No window to perch on.
            return;
        }

        Trick = trick;
        TrickProgress = 0;
        _trickTime = 0;
        _trickFacingRight = FacingRight;
        _trickWalkOrigin = Position;
        if (trick is AnimalTrick.Walk or AnimalTrick.Zoomies)
        {
            _trickWalkStep = TrickWalkStep.Out;
            _trickWalkLegsLeft = _random.Next(TrickWalkMinLegs, TrickWalkMaxLegs + 1) - 1;
            _trickWalkTarget = GetTrickWalkTarget(input);
        }
        else if (trick == AnimalTrick.BunnyHops)
        {
            _trickWalkTarget = GetTrickWalkTarget(input);
        }
        else if (trick == AnimalTrick.ParrotPerch)
        {
            _perchStep = PerchStep.FlyOut;
            _trickWalkTarget = perchTarget;
            _perchOutDistance = Math.Max(1, ScreenPoint.Distance(Position, perchTarget));
        }
    }

    private bool TryStartTrick(double deltaSeconds, in AnimalInput input)
    {
        // Only an awake animal standing still plays tricks.
        if (State != AnimalAnimationState.Idle || Velocity != ScreenPoint.Zero)
        {
            return false;
        }

        _trickCooldown -= deltaSeconds;
        if (_trickCooldown > 0)
        {
            return false;
        }

        var tricks = _options.Tricks;
        if (tricks.Count == 0)
        {
            _trickCooldown = GetNextTrickInterval();
            return false;
        }

        StartTrick(tricks[_random.Next(tricks.Count)], input);
        if (Trick == AnimalTrick.None)
        {
            // The trick cannot be played now, for example the perch without any windows.
            _trickCooldown = GetNextTrickInterval();
            return false;
        }

        return true;
    }

    private void StopTrick()
    {
        if (Trick == AnimalTrick.None)
        {
            return;
        }

        Trick = AnimalTrick.None;
        TrickProgress = 0;
        _perchStep = PerchStep.None;
        _trickCooldown = GetNextTrickInterval();
    }

    private void UpdateTrick(double deltaSeconds, in AnimalInput input)
    {
        _trickTime += deltaSeconds;
        var duration = Trick switch
        {
            AnimalTrick.LookAround => LookAroundGlanceSeconds * LookAroundGlances,
            AnimalTrick.Hop => HopDurationSeconds,
            AnimalTrick.Speak or AnimalTrick.Emote => SpeakDurationSeconds,
            AnimalTrick.Wiggle => WiggleDurationSeconds,
            AnimalTrick.Shake => ShakeDurationSeconds,
            AnimalTrick.Spin => SpinDurationSeconds,
            AnimalTrick.BunnyHops => BunnyHopDurationSeconds * BunnyHopCount,
            AnimalTrick.Happy => HappyJumpDurationSeconds * HappyJumpCount,
            _ => _options.TrickDurations.GetValueOrDefault(Trick),
        };

        var state = AnimalAnimationState.Idle;
        var isFinished = false;
        var previousPosition = Position;
        if (Trick is AnimalTrick.Walk or AnimalTrick.Zoomies)
        {
            (state, isFinished) = UpdateTrickWalk(deltaSeconds, input);
        }
        else if (Trick == AnimalTrick.ParrotPerch)
        {
            (state, isFinished) = UpdateParrotPerch(deltaSeconds, input);
        }
        else
        {
            Velocity = ScreenPoint.Zero;
            TrickProgress = Math.Min(1, _trickTime / duration);
            isFinished = _trickTime >= duration;
            if (Trick == AnimalTrick.BunnyHops)
            {
                UpdateBunnyHops(input);
            }
            else if (Trick == AnimalTrick.LookAround)
            {
                // Looks away and back again on every other glance.
                var glance = Math.Min((int)(_trickTime / LookAroundGlanceSeconds), LookAroundGlances - 1);
                FacingRight = glance % 2 == 0 ? _trickFacingRight : !_trickFacingRight;
            }
            else
            {
                FacingRight = input.CursorPosition.X >= Position.X;
            }
        }

        State = state;
        Phase = WrapPhase(Phase + GetPhaseDelta(state, (Position - previousPosition).Length, deltaSeconds, input));
        UpdateBlink(deltaSeconds, state);
        if (isFinished)
        {
            StopTrick();
        }
    }

    private (AnimalAnimationState State, bool IsFinished) UpdateTrickWalk(double deltaSeconds, in AnimalInput input)
    {
        var isZoomies = Trick == AnimalTrick.Zoomies;
        if (_trickWalkStep == TrickWalkStep.Rest)
        {
            if (_trickTime >= (isZoomies ? ZoomiesRestSeconds : TrickWalkRestSeconds))
            {
                // Wanders a few legs, then walks back home.
                if (_trickWalkLegsLeft > 0)
                {
                    _trickWalkLegsLeft--;
                    _trickWalkTarget = GetTrickWalkTarget(input);
                    _trickWalkStep = TrickWalkStep.Out;
                }
                else
                {
                    _trickWalkStep = TrickWalkStep.Back;
                }
            }

            return (AnimalAnimationState.Idle, false);
        }

        var target = input.Bounds.Clamp(_trickWalkStep == TrickWalkStep.Out ? _trickWalkTarget : _trickWalkOrigin);
        var toTarget = target - Position;
        var distance = toTarget.Length;
        var walkSpeed = (isZoomies ? _options.RunSpeed : _options.WalkSpeed) * Math.Max(0, input.SpeedMultiplier);
        if (distance < 1 || walkSpeed <= 0)
        {
            Position = target;
            Velocity = ScreenPoint.Zero;
            _trickTime = 0;
            if (_trickWalkStep == TrickWalkStep.Back)
            {
                return (AnimalAnimationState.Idle, true);
            }

            _trickWalkStep = TrickWalkStep.Rest;
            return (AnimalAnimationState.Idle, false);
        }

        var desired = toTarget.Normalized() * Math.Min(walkSpeed, distance / deltaSeconds);
        var smoothing = 1 - Math.Exp(-_options.Responsiveness * deltaSeconds);
        Velocity += (desired - Velocity) * smoothing;
        Position = input.Bounds.Clamp(Position + (Velocity * deltaSeconds));
        if (Math.Abs(Velocity.X) > _options.FacingThreshold)
        {
            FacingRight = Velocity.X > 0;
        }

        return (isZoomies ? AnimalAnimationState.Run : AnimalAnimationState.Walk, false);
    }

    // The nearest window's top frame: the animal perches on the closest point of it with its feet on the frame.
    private bool TryGetPerchTarget(in AnimalInput input, out ScreenPoint target)
    {
        target = ScreenPoint.Zero;
        if (input.Windows is not { Count: > 0 } windows)
        {
            return false;
        }

        var feet = _options.PerchFootOffset * GetSpriteSize(input);
        var bestDistance = double.MaxValue;
        foreach (var window in windows)
        {
            if (window.IsEmpty)
            {
                continue;
            }

            var x = Math.Clamp(Position.X, window.Left, window.Right);
            var offset = new ScreenPoint(x >= Position.X ? feet.X : -feet.X, feet.Y);
            var candidate = input.Bounds.Clamp(new ScreenPoint(x, window.Top) - offset);
            var distance = ScreenPoint.Distance(candidate, Position);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                target = candidate;
            }
        }

        return bestDistance < double.MaxValue;
    }

    // Flies to the top frame of the nearest window at the run speed, which for the parrot is the flight,
    // sits on it for a while and flies back home.
    private (AnimalAnimationState State, bool IsFinished) UpdateParrotPerch(double deltaSeconds, in AnimalInput input)
    {
        if (_perchStep == PerchStep.Perch)
        {
            Velocity = ScreenPoint.Zero;
            FacingRight = input.CursorPosition.X >= Position.X;
            TrickProgress = 0.4 + (0.2 * Math.Min(1, _trickTime / PerchSeconds));
            if (_trickTime >= PerchSeconds)
            {
                _perchStep = PerchStep.FlyBack;
                _trickTime = 0;
                _perchBackDistance = Math.Max(1, ScreenPoint.Distance(Position, input.Bounds.Clamp(_trickWalkOrigin)));
            }

            return (AnimalAnimationState.Idle, false);
        }

        var isOut = _perchStep == PerchStep.FlyOut;
        var target = input.Bounds.Clamp(isOut ? _trickWalkTarget : _trickWalkOrigin);
        var toTarget = target - Position;
        var distance = toTarget.Length;
        var flightSpeed = _options.RunSpeed * Math.Max(0, input.SpeedMultiplier);
        var covered = 1 - Math.Min(1, distance / (isOut ? _perchOutDistance : _perchBackDistance));
        TrickProgress = isOut ? 0.4 * covered : 0.6 + (0.4 * covered);
        if (distance < 1 || flightSpeed <= 0)
        {
            Position = target;
            Velocity = ScreenPoint.Zero;
            _trickTime = 0;
            if (!isOut)
            {
                return (AnimalAnimationState.Idle, true);
            }

            _perchStep = PerchStep.Perch;
            return (AnimalAnimationState.Idle, false);
        }

        var desired = toTarget.Normalized() * Math.Min(flightSpeed, distance / deltaSeconds);
        var smoothing = 1 - Math.Exp(-_options.Responsiveness * deltaSeconds);
        Velocity += (desired - Velocity) * smoothing;
        Position = input.Bounds.Clamp(Position + (Velocity * deltaSeconds));
        if (Math.Abs(Velocity.X) > _options.FacingThreshold)
        {
            FacingRight = Velocity.X > 0;
        }

        return (AnimalAnimationState.Run, false);
    }

    private void UpdateBunnyHops(in AnimalInput input)
    {
        // The animal moves only while in the air, half of the hops out to the target and half back.
        const int hopsOneWay = BunnyHopCount / 2;
        var hops = TrickProgress * BunnyHopCount;
        var hop = Math.Min((int)hops, BunnyHopCount - 1);
        var air = Math.Clamp((hops - hop - HopCrouchFraction) / (1 - (2 * HopCrouchFraction)), 0, 1);
        var isBack = hop >= hopsOneWay;
        var along = ((hop % hopsOneWay) + ((1 - Math.Cos(Math.PI * air)) / 2)) / hopsOneWay;
        var (from, to) = isBack ? (_trickWalkTarget, _trickWalkOrigin) : (_trickWalkOrigin, _trickWalkTarget);
        Position = input.Bounds.Clamp(from + ((to - from) * along));

        if (Math.Abs(to.X - from.X) > 1)
        {
            FacingRight = to.X > from.X;
        }
    }

    private ScreenPoint GetTrickWalkTarget(in AnimalInput input)
    {
        var spriteSize = input.SpriteSize > 0 ? input.SpriteSize : DefaultSpriteSize;
        var range = _options.TrickWalkMaxDistance - _options.TrickWalkMinDistance;
        var distance = (_options.TrickWalkMinDistance + (_random.NextDouble() * Math.Max(0, range))) * spriteSize;
        if (Trick == AnimalTrick.Zoomies)
        {
            distance *= ZoomiesDistanceFactor;
        }

        var angle = _random.NextDouble() * TwoPi;
        var offset = new ScreenPoint(Math.Cos(angle) * distance, Math.Sin(angle) * distance);

        // Near the edge of the screen turn away from it, like a ball bouncing off a wall.
        var bounds = input.Bounds;
        var unclamped = Position + offset;
        if (unclamped.X < Math.Min(bounds.Left, bounds.Right) || unclamped.X > Math.Max(bounds.Left, bounds.Right))
        {
            offset = new ScreenPoint(-offset.X, offset.Y);
        }

        if (unclamped.Y < Math.Min(bounds.Top, bounds.Bottom) || unclamped.Y > Math.Max(bounds.Top, bounds.Bottom))
        {
            offset = new ScreenPoint(offset.X, -offset.Y);
        }

        var target = bounds.Clamp(Position + offset);
        return target;
    }

    private static double GetSpriteSize(in AnimalInput input) => input.SpriteSize > 0 ? input.SpriteSize : DefaultSpriteSize;

    private static double SmoothStep(double value)
    {
        var t = Math.Clamp(value, 0, 1);
        return t * t * (3 - (2 * t));
    }

    private (ScreenPoint Target, AnimalAnimationState State, double Speed, bool IsStop) GetPounceApproach(
        PounceOptions pounce,
        double cursorDistance,
        in AnimalInput input)
    {
        var spriteSize = GetSpriteSize(input);
        var landing = GetPounceLanding(pounce, input, spriteSize);
        var toLanding = landing - Position;
        var landingDistance = toLanding.Length;
        var leap = pounce.LeapDistance * spriteSize;
        if (landingDistance <= leap + PounceStopTolerance)
        {
            return (Position, AnimalAnimationState.Idle, 0, true);
        }

        // Heads for the point a leap away from the landing point: runs or walks there as usual, sneaks when close.
        var target = input.Bounds.Clamp(landing - (toLanding.Normalized() * leap));
        var speedMultiplier = Math.Max(0, input.SpeedMultiplier);
        if (landingDistance <= pounce.SneakDistance * spriteSize)
        {
            return (target, AnimalAnimationState.Walk, pounce.SneakSpeed * speedMultiplier, false);
        }

        return cursorDistance >= _options.RunDistance
            ? (target, AnimalAnimationState.Run, _options.RunSpeed * speedMultiplier, false)
            : (target, AnimalAnimationState.Walk, _options.WalkSpeed * speedMultiplier, false);
    }

    // The animal lands with the front paws on the cursor. It turns to the other side only when the cursor is well
    // behind it, so it does not turn back and forth when the cursor is right above or below it.
    private ScreenPoint GetPounceLanding(PounceOptions pounce, in AnimalInput input, double spriteSize)
    {
        var paws = pounce.PawOffset * spriteSize;
        var cursor = input.CursorPosition;
        if (cursor.X > Position.X + paws.X)
        {
            _pounceFacingRight = true;
        }
        else if (cursor.X < Position.X - paws.X)
        {
            _pounceFacingRight = false;
        }

        var offset = new ScreenPoint(_pounceFacingRight ? paws.X : -paws.X, paws.Y);
        return input.Bounds.Clamp(cursor - offset);
    }

    private void StartPounceHunt(PounceOptions pounce)
    {
        _pounceStep = PounceStep.Hunt;
        Trick = pounce.Trick;
        TrickProgress = 0;
        _trickTime = 0;
        FacingRight = _pounceFacingRight;
        _pounceFrom = Position;
        _pounceTo = Position;
    }

    // The animal hunts the cursor in place, keeping an eye on it, then leaps and lands on it. It gets up and chases
    // the cursor again if the cursor gets away before the leap.
    private void UpdatePounceHunt(double deltaSeconds, in AnimalInput input, PounceOptions pounce)
    {
        _trickTime += deltaSeconds;
        var duration = _options.TrickDurations.GetValueOrDefault(Trick);
        TrickProgress = duration > 0 ? Math.Min(1, _trickTime / duration) : 1;
        Velocity = ScreenPoint.Zero;
        if (TrickProgress < pounce.TakeoffProgress)
        {
            var spriteSize = GetSpriteSize(input);
            var landing = GetPounceLanding(pounce, input, spriteSize);
            if (ScreenPoint.Distance(landing, Position) > pounce.SneakDistance * spriteSize)
            {
                StopTrick();
                _pounceStep = PounceStep.Approach;
            }

            FacingRight = _pounceFacingRight;
            _pounceFrom = Position;
            _pounceTo = landing;
        }
        else
        {
            // Cannot turn in the air.
            var flightTime = pounce.LandingProgress - pounce.TakeoffProgress;
            var flight = flightTime > 0 ? (TrickProgress - pounce.TakeoffProgress) / flightTime : 1;
            Position = input.Bounds.Clamp(_pounceFrom + ((_pounceTo - _pounceFrom) * SmoothStep(flight)));
        }

        State = AnimalAnimationState.Idle;
        Phase = WrapPhase(Phase + GetPhaseDelta(State, 0, deltaSeconds, input));
        UpdateBlink(deltaSeconds, State);
        if (_pounceStep == PounceStep.Hunt && _trickTime >= duration)
        {
            StopTrick();
            _pounceStep = PounceStep.None;
        }
    }

    private void CancelPounce()
    {
        if (_pounceStep == PounceStep.Hunt)
        {
            StopTrick();
        }

        _pounceStep = PounceStep.None;
    }

    private double GetNextTrickInterval()
    {
        var range = _options.TrickMaxIntervalSeconds - _options.TrickMinIntervalSeconds;
        return _options.TrickMinIntervalSeconds + (_random.NextDouble() * Math.Max(0, range));
    }

    private (AnimalAnimationState State, double Speed) GetTargetMotion(
        double cursorDistance,
        double targetDistance,
        double catchRadius,
        in AnimalInput input)
    {
        if (input.IsPaused || targetDistance < 1e-6 || cursorDistance <= catchRadius)
        {
            return _cursorIdleTime >= _options.SleepAfterSeconds
                ? (AnimalAnimationState.Sleep, 0)
                : (AnimalAnimationState.Idle, 0);
        }

        var isRunning = cursorDistance >= _options.RunDistance;
        var baseSpeed = isRunning ? _options.RunSpeed : _options.WalkSpeed;
        return isRunning
            ? (AnimalAnimationState.Run, baseSpeed * Math.Max(0, input.SpeedMultiplier))
            : (AnimalAnimationState.Walk, baseSpeed * Math.Max(0, input.SpeedMultiplier));
    }

    private void TrackCursorActivity(ScreenPoint cursorPosition, double deltaSeconds)
    {
        if (ScreenPoint.Distance(cursorPosition, _cursorPosition) > _options.CursorMoveThreshold)
        {
            _cursorPosition = cursorPosition;
            _cursorIdleTime = 0;
        }
        else
        {
            _cursorIdleTime += deltaSeconds;
        }
    }

    private void UpdateBlink(double deltaSeconds, AnimalAnimationState state)
    {
        if (state is AnimalAnimationState.Sleep or AnimalAnimationState.Dragged)
        {
            IsBlinking = false;
            return;
        }

        if (_blinkTimeLeft > 0)
        {
            _blinkTimeLeft = Math.Max(0, _blinkTimeLeft - deltaSeconds);
            IsBlinking = _blinkTimeLeft > 0;
            if (!IsBlinking)
            {
                _blinkCooldown = GetNextBlinkInterval();
            }

            return;
        }

        _blinkCooldown -= deltaSeconds;
        if (_blinkCooldown <= 0)
        {
            _blinkTimeLeft = _options.BlinkDurationSeconds;
            IsBlinking = true;
        }
    }

    private double GetNextBlinkInterval()
    {
        var range = _options.BlinkMaxIntervalSeconds - _options.BlinkMinIntervalSeconds;
        return _options.BlinkMinIntervalSeconds + (_random.NextDouble() * Math.Max(0, range));
    }

    private double GetPhaseDelta(
        AnimalAnimationState state,
        double distance,
        double deltaSeconds,
        in AnimalInput input)
    {
        if (state is not (AnimalAnimationState.Walk or AnimalAnimationState.Run))
        {
            return deltaSeconds * GetPhaseRate(state);
        }

        var strideLength = state == AnimalAnimationState.Run ? _options.RunStrideLength : _options.WalkStrideLength;
        var stride = strideLength * input.SpriteSize;
        if (stride > 0)
        {
            // One cycle per stride, a planted foot then moves back exactly as fast as the animal moves forward.
            return distance / stride * TwoPi;
        }

        return deltaSeconds * GetPhaseRate(state) * Math.Max(0.2, input.SpeedMultiplier);
    }

    private static double GetPhaseRate(AnimalAnimationState state) => state switch
    {
        AnimalAnimationState.Walk => WalkPhaseRate,
        AnimalAnimationState.Run => RunPhaseRate,
        AnimalAnimationState.Sleep => SleepPhaseRate,
        AnimalAnimationState.Dragged => DraggedPhaseRate,
        _ => IdlePhaseRate,
    };

    private static double WrapPhase(double phase)
    {
        phase %= PhasePeriod;
        return phase < 0 ? phase + PhasePeriod : phase;
    }
}

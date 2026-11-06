using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace AirPlayWin.Controls;

public enum MascotEvent { Connected, Disconnected, FileReceived, MusicStarted, MusicStopped }

/// <summary>
/// Chibi puppy mascot that lives along the bottom of the window: wanders, sits, sleeps, follows
/// the cursor with its eyes, jumps and "talks" when clicked and reacts to receiver events.
/// Host it inside a Canvas; call <see cref="SetArea"/> when the canvas width changes.
/// </summary>
public partial class DogeMascot : UserControl
{
    private enum Mode { Idle, Walk, Sit, Sleep, Jump, Dance }

    private const double WalkSpeed = 55, RunSpeed = 150, Gravity = 1500;
    private static readonly TimeSpan SleepAfter = TimeSpan.FromSeconds(50);
    private static readonly Brush LineBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x4A, 0x2C, 0x24)));
    private static readonly Brush BubbleBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xFB, 0xF4, 0xEA)));
    private static readonly Brush HeartBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xE5, 0x48, 0x4D)));
    private static readonly Brush ZzzBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xA3, 0xA3, 0xA3)));

    private readonly Random _rng = new();
    private Mode _mode = Mode.Idle;
    private double _x = 40, _targetX, _areaWidth = 600, _t;
    private double _y, _vy;                 // jump height above the floor and vertical speed
    private int _dir = 1;                   // 1 = facing right
    private DateTime _modeUntil = DateTime.UtcNow.AddSeconds(2);
    private DateTime _lastInteraction = DateTime.UtcNow;
    private DateTime _nextBlink = DateTime.UtcNow.AddSeconds(2);
    private DateTime _blinkEnd, _happyUntil;
    private bool _hover, _music, _running;
    private Mode _afterJump = Mode.Idle;
    private TimeSpan _lastFrame;
    private readonly bool _reducedMotion = !SystemParameters.ClientAreaAnimation;

    public DogeMascot()
    {
        InitializeComponent();
        // both eyes share transforms so they look and blink together
        Pupil2.RenderTransform = PupilMove;
        EyeLid2.RenderTransform = LidScale;

        Dog.MouseEnter += (_, _) => { _hover = true; _lastInteraction = DateTime.UtcNow; };
        Dog.MouseLeave += (_, _) => _hover = false;
        Dog.MouseLeftButtonDown += OnPet;
        Loaded += (_, _) => Start();
        Unloaded += (_, _) => Stop();
        IsVisibleChanged += (_, _) => { if (IsVisible) Start(); else Stop(); };
    }

    private static Brush Frozen(Brush b) { b.Freeze(); return b; }

    /// <summary>Width the puppy may roam in (the host canvas width).</summary>
    public void SetArea(double width)
    {
        _areaWidth = Math.Max(Width + 20, width);
        _x = Math.Clamp(_x, 0, _areaWidth - Width);
        Canvas.SetLeft(this, _x);
    }

    public void Start()
    {
        if (_running || !IsVisible) return;
        _running = true;
        _lastFrame = TimeSpan.Zero;
        CompositionTarget.Rendering += OnFrame;
    }

    public void Stop()
    {
        if (!_running) return;
        _running = false;
        CompositionTarget.Rendering -= OnFrame;
    }

    // ---------- reactions ----------

    public void React(MascotEvent e)
    {
        switch (e)
        {
            case MascotEvent.Connected:
                Wake();
                Jump(330);
                Say(Pick("¡Hola!", "¡Llegó alguien!", "wow. conexión"));
                Hearts(2);
                break;
            case MascotEvent.Disconnected:
                Say(Pick("¡Adiós!", "¿Ya te vas?"));
                break;
            case MascotEvent.FileReceived:
                Wake();
                _targetX = _x < _areaWidth / 2 ? _areaWidth - Width - 10 : 10;   // dash to deliver it
                SetMode(Mode.Walk, TimeSpan.FromSeconds(6));
                _happyUntil = DateTime.UtcNow.AddSeconds(4);
                Say(Pick("¡Te traje algo!", "very archivo"));
                Hearts(2);
                break;
            case MascotEvent.MusicStarted:
                _music = true;
                Wake();
                Say(Pick("♪ ♫", "¡A bailar!", "so música"));
                SetMode(Mode.Dance, TimeSpan.FromHours(1));
                break;
            case MascotEvent.MusicStopped:
                _music = false;
                if (_mode == Mode.Dance) SetMode(Mode.Sit, TimeSpan.FromSeconds(4));
                break;
        }
    }

    private void OnPet(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        _lastInteraction = DateTime.UtcNow;
        if (_mode == Mode.Sleep)
        {
            Wake();
            Say(Pick("¿Eh?… ¡Hola!", "5 minutitos más…"));
            return;
        }
        Say(Pick("¡Guau!", "¡Guau guau!", "¿Jugamos?", "¡Más mimos!", "wow", "much AirPlay", "♥"));
        Hearts(_rng.Next(1, 4));
        _happyUntil = DateTime.UtcNow.AddSeconds(3);
        Jump(_rng.Next(260, 380));
    }

    // ---------- frame loop ----------

    private void OnFrame(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (now == _lastFrame) return;
        double dt = _lastFrame == TimeSpan.Zero ? 0.016 : Math.Min(0.05, (now - _lastFrame).TotalSeconds);
        _lastFrame = now;
        _t += dt;
        Update(dt);
    }

    private void Update(double dt)
    {
        var nowUtc = DateTime.UtcNow;
        bool happy = nowUtc < _happyUntil || _hover || _mode is Mode.Jump or Mode.Dance;

        // ----- state machine -----
        switch (_mode)
        {
            case Mode.Idle:
            case Mode.Sit:
                if (nowUtc - _lastInteraction > SleepAfter && !_music) SetMode(Mode.Sleep, TimeSpan.FromHours(1));
                else if (nowUtc >= _modeUntil) ChooseNext();
                break;

            case Mode.Walk:
                double speed = nowUtc < _happyUntil ? RunSpeed : WalkSpeed;
                double dx = _targetX - _x;
                if (Math.Abs(dx) < 2 || nowUtc >= _modeUntil)
                    SetMode(_music ? Mode.Dance : (_rng.NextDouble() < 0.5 ? Mode.Sit : Mode.Idle), TimeSpan.FromSeconds(_rng.Next(3, 7)));
                else
                {
                    _dir = Math.Sign(dx);
                    _x += _dir * Math.Min(Math.Abs(dx), speed * dt);
                }
                break;

            case Mode.Jump:
                _vy -= Gravity * dt;
                _y += _vy * dt;
                if (_y <= 0)
                {
                    _y = 0; _vy = 0;
                    SetMode(_music ? Mode.Dance : _afterJump, TimeSpan.FromSeconds(_rng.Next(2, 5)));
                }
                break;

            case Mode.Dance:
                if (!_music) SetMode(Mode.Idle, TimeSpan.FromSeconds(2));
                else if (_rng.NextDouble() < dt * 0.15) Jump(220);
                break;

            case Mode.Sleep:
                if (_rng.NextDouble() < dt * 0.6) Zzz();
                break;
        }

        // ----- pose -----
        Canvas.SetLeft(this, _x);
        Facing.ScaleX = _dir;

        bool walking = _mode == Mode.Walk, sitting = _mode == Mode.Sit, sleeping = _mode == Mode.Sleep;
        bool dancing = _mode == Mode.Dance, jumping = _mode == Mode.Jump;

        // paws: alternate steps while walking, tap while dancing
        double stepFreq = nowUtc < _happyUntil ? 18 : 11;
        double step = walking ? Math.Sin(_t * stepFreq) : dancing ? Math.Sin(_t * 7) : 0;
        PawLMove.Y = -Math.Max(0, step) * 5;
        PawRMove.Y = -Math.Max(0, -step) * 5;

        // body: breathing, waddle while walking, sway while dancing, squash on jump, lie down asleep
        double breathe = Math.Sin(_t * (sleeping ? 2.2 : 3.2)) * (sleeping ? 0.03 : 0.012);
        double bob = dancing ? Math.Abs(Math.Sin(_t * 7)) * 7 : walking ? Math.Abs(Math.Sin(_t * stepFreq)) * 2.5 : 0;
        Squash.ScaleY = (sleeping ? 0.86 : 1) + breathe + (jumping ? Math.Clamp(_vy / 4000, -0.06, 0.08) : 0);
        Squash.ScaleX = (sleeping ? 1.06 : 1) - breathe * 0.5;
        Lean.Angle = walking ? Math.Sin(_t * stepFreq) * 3 : dancing ? Math.Sin(_t * 3.5) * 7 : 0;
        Lift.Y = -(_y + bob);
        ShadowScale.ScaleX = ShadowScale.ScaleY = Math.Clamp(1 - _y / 260, 0.45, 1);
        Shadow.Opacity = 0.3 * ShadowScale.ScaleX;

        // head: tilt when hovered/sitting, rock when dancing, droop when sleeping
        HeadMove.Y = sleeping ? 6 : 0;
        HeadRot.Angle = dancing ? Math.Sin(_t * 7) * 9
                      : sleeping ? 10
                      : _hover ? -10
                      : sitting ? -5 + Math.Sin(_t * 0.8) * 2
                      : Math.Sin(_t * 0.7) * 2.5;

        // floppy ears: flap when moving, perk up on jumps
        double flap = walking || dancing ? Math.Sin(_t * stepFreq) * 8 : Math.Sin(_t * 1.3) * 1.5;
        EarLRot.Angle = flap + (jumping ? -18 : 0);
        EarRRot.Angle = -flap + (jumping ? 18 : 0);

        // tail: fast wag when happy
        double wagSpeed = happy ? 20 : sleeping ? 1.5 : 6;
        double wagAmp = happy ? 22 : sleeping ? 3 : 10;
        TailRot.Angle = Math.Sin(_t * wagSpeed) * wagAmp;

        // face
        EyesOpen.Opacity = sleeping ? 0 : 1;
        ClosedEye.Opacity = sleeping ? 1 : 0;
        Tongue.Opacity = sleeping ? 0 : 1;
        if (!sleeping && nowUtc >= _nextBlink)
        {
            _blinkEnd = nowUtc.AddMilliseconds(130);
            _nextBlink = nowUtc.AddSeconds(2 + _rng.NextDouble() * 4);
        }
        LidScale.ScaleY = nowUtc < _blinkEnd ? 1 : 0;
        LookAtCursor();
    }

    private void LookAtCursor()
    {
        Point p = Mouse.GetPosition(Dog);   // dog's (possibly flipped) coordinate space
        double ax = p.X - 85, ay = p.Y - 37;
        double len = Math.Max(1, Math.Sqrt(ax * ax + ay * ay));
        bool near = len < 450;
        PupilMove.X = near ? ax / len * 1.6 : 0;
        PupilMove.Y = near ? ay / len * 1.3 : 0;
    }

    // ---------- helpers ----------

    private void ChooseNext()
    {
        if (_music) { SetMode(Mode.Dance, TimeSpan.FromHours(1)); return; }
        double r = _rng.NextDouble();
        if (_reducedMotion) { SetMode(r < 0.5 ? Mode.Sit : Mode.Idle, TimeSpan.FromSeconds(_rng.Next(4, 9))); return; }
        if (r < 0.45)
        {
            _targetX = _rng.NextDouble() * Math.Max(0, _areaWidth - Width);
            SetMode(Mode.Walk, TimeSpan.FromSeconds(20));
        }
        else if (r < 0.8) SetMode(Mode.Sit, TimeSpan.FromSeconds(_rng.Next(4, 9)));
        else SetMode(Mode.Idle, TimeSpan.FromSeconds(_rng.Next(2, 5)));
    }

    private void SetMode(Mode m, TimeSpan duration)
    {
        _mode = m;
        _modeUntil = DateTime.UtcNow + duration;
    }

    private void Jump(double velocity)
    {
        if (_reducedMotion) { _happyUntil = DateTime.UtcNow.AddSeconds(2); return; }
        if (_mode != Mode.Jump) _afterJump = _mode is Mode.Walk or Mode.Sleep or Mode.Jump ? Mode.Idle : _mode;
        _vy = velocity;
        _y = Math.Max(_y, 0.1);
        _mode = Mode.Jump;
    }

    private void Wake()
    {
        _lastInteraction = DateTime.UtcNow;
        if (_mode == Mode.Sleep) SetMode(Mode.Sit, TimeSpan.FromSeconds(3));
    }

    private string Pick(params string[] options) => options[_rng.Next(options.Length)];

    /// <summary>Sticker-style speech bubble above the head that pops in, floats and fades.</summary>
    private void Say(string text)
    {
        var bubble = new Border
        {
            Background = BubbleBrush,
            BorderBrush = LineBrush,
            BorderThickness = new Thickness(2.2),
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(9, 3, 9, 4),
            Opacity = 0,
            Child = new TextBlock
            {
                Text = text,
                Foreground = LineBrush,
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"),
            },
        };
        bubble.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double headX = _dir > 0 ? 82 : 68;
        Canvas.SetLeft(bubble, headX - bubble.DesiredSize.Width / 2);
        Canvas.SetTop(bubble, -18);
        var scale = new ScaleTransform(0.6, 0.6);
        var move = new TranslateTransform();
        var tg = new TransformGroup();
        tg.Children.Add(scale);
        tg.Children.Add(move);
        bubble.RenderTransformOrigin = new Point(0.5, 1);
        bubble.RenderTransform = tg;
        Particles.Children.Add(bubble);

        var pop = new DoubleAnimation(0.6, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = new BackEase { Amplitude = 0.5, EasingMode = EasingMode.EaseOut } };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
        move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -10, TimeSpan.FromMilliseconds(2000)));
        var fade = new DoubleAnimationUsingKeyFrames();
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(140))));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1600))));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(2000))));
        fade.Completed += (_, _) => Particles.Children.Remove(bubble);
        bubble.BeginAnimation(OpacityProperty, fade);
    }

    private void Hearts(int count)
    {
        for (int i = 0; i < count; i++)
            Float("♥", HeartBrush, 16 + _rng.Next(0, 6), (_dir > 0 ? 40 : 100) + _rng.Next(-10, 11), 40 + _rng.Next(-8, 8), i * 200);
    }

    private void Zzz() => Float("z", ZzzBrush, 11 + _rng.Next(0, 6), _dir > 0 ? 108 : 34, 14, 0);

    private void Float(string text, Brush brush, double size, double x, double y, int delayMs)
    {
        var tb = new TextBlock { Text = text, Foreground = brush, FontSize = size, FontWeight = FontWeights.Bold, Opacity = 0 };
        Canvas.SetLeft(tb, x);
        Canvas.SetTop(tb, y);
        var move = new TranslateTransform();
        tb.RenderTransform = move;
        Particles.Children.Add(tb);

        var begin = TimeSpan.FromMilliseconds(delayMs);
        var dur = new Duration(TimeSpan.FromMilliseconds(1300));
        var up = new DoubleAnimation(0, -38, dur) { BeginTime = begin, EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
        var side = new DoubleAnimation(0, _rng.Next(-10, 11), dur) { BeginTime = begin };
        var fade = new DoubleAnimationUsingKeyFrames { BeginTime = begin };
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(150))));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1300))));
        fade.Completed += (_, _) => Particles.Children.Remove(tb);
        move.BeginAnimation(TranslateTransform.YProperty, up);
        move.BeginAnimation(TranslateTransform.XProperty, side);
        tb.BeginAnimation(OpacityProperty, fade);
    }
}

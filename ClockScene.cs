using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace Egc;

/// <summary>
/// Tema A: ceas analogic desenat integral în fragment shader (clock.frag) pe un singur Quad.
///   - Unghiurile acelor sunt calculate în C# din timpul de joc (secundarul sare o dată pe secundă cu EaseOut);
///   - Space trece lin între tema de zi și cea de noapte (Tween).
/// </summary>
public sealed class ClockScene : Scene
{
    private const string ToggleTheme = "ceas: temă zi / noapte";

    private const float TwoPi = MathF.PI * 2.0f;
    private const float SecondJumpDuration = 0.22f;

    // Tema de zi
    private static readonly Vector3 DayDial = new(0.95f, 0.93f, 0.88f);
    private static readonly Vector3 DayMark = new(0.11f, 0.12f, 0.15f);
    private static readonly Vector3 DayRim = new(0.76f, 0.62f, 0.34f);
    private static readonly Vector3 DayAccent = new(0.84f, 0.17f, 0.15f);

    // Tema de noapte
    private static readonly Vector3 NightDial = new(0.08f, 0.10f, 0.15f);
    private static readonly Vector3 NightMark = new(0.55f, 0.92f, 0.85f);
    private static readonly Vector3 NightRim = new(0.36f, 0.42f, 0.52f);
    private static readonly Vector3 NightAccent = new(1.00f, 0.55f, 0.20f);

    private Material _clock = null!;
    private bool _isNight;

    private Tween _dialColor = null!, _markColor = null!, _rimColor = null!, _accentColor = null!;
    private Tween _nightMix = null!;

    private double _clockSeconds;

    public override string Name => "ceas";

    public override IEnumerable<string> ActionNames => new[] { ToggleTheme };

    public override string Status
    {
        get
        {
            (int h, int m, int s) = CurrentHms();
            return $"ora {h:00}:{m:00}:{s:00} | tema: {(_isNight ? "noapte" : "zi")}";
        }
    }

    protected override void Load(Input input)
    {
        CameraPosition = new Vector3(0.0f, 0.0f, 4.8f);
        CameraTarget = Vector3.Zero;

        input.Bind(ToggleTheme, Keys.Space);

        // Pornim de la ora curentă a sistemului, apoi avansăm exclusiv cu timpul de joc (dt).
        _clockSeconds = DateTime.Now.TimeOfDay.TotalSeconds;

        Mesh quad = AddMesh(Shapes.Quad(3.4f, 3.4f));

        _clock = AddMaterial("ceas", "procedural.vert", "clock.frag")
            .Param("uRimWidth", 0.02f, 0.10f, 0.055f)
            .Param("uTickLength", 0.04f, 0.14f, 0.085f)
            .Param("uShowSecondHand", 0, 1, 1);
        _clock.Transparent = true;

        _dialColor = new Tween(DayDial, DayDial, 0.8f, Easing.EaseInOut);
        _markColor = new Tween(DayMark, DayMark, 0.8f, Easing.EaseInOut);
        _rimColor = new Tween(DayRim, DayRim, 0.8f, Easing.EaseInOut);
        _accentColor = new Tween(DayAccent, DayAccent, 0.8f, Easing.EaseInOut);
        _nightMix = Tween.Float(0.0f, 0.0f, 0.8f, Easing.EaseInOut);

        ApplyUniforms();
        AddObject("ceas", quad, _clock);
    }

    public override void Update(float dt, Input input)
    {
        base.Update(dt, input);

        _clockSeconds += dt;

        if (input.WasPressed(ToggleTheme))
        {
            _isNight = !_isNight;
            _dialColor.GoTo(_isNight ? NightDial : DayDial, 0.8f);
            _markColor.GoTo(_isNight ? NightMark : DayMark, 0.8f);
            _rimColor.GoTo(_isNight ? NightRim : DayRim, 0.8f);
            _accentColor.GoTo(_isNight ? NightAccent : DayAccent, 0.8f);
            _nightMix.GoTo(_isNight ? 1.0f : 0.0f, 0.8f);
            ConsolePanel.PrintMessage($"temă ceas: {(_isNight ? "noapte" : "zi")}");
        }

        _dialColor.Update(dt);
        _markColor.Update(dt);
        _rimColor.Update(dt);
        _accentColor.Update(dt);
        _nightMix.Update(dt);

        ApplyUniforms();
    }

    private void ApplyUniforms()
    {
        double wholeSec = Math.Floor(_clockSeconds);
        float frac = (float)(_clockSeconds - wholeSec);
        float jumpT = MathF.Min(frac / SecondJumpDuration, 1.0f);
        double smoothSec = wholeSec + Easing.EaseOut(jumpT);

        float secondAngle = (float)((smoothSec % 60.0) / 60.0) * TwoPi;
        float minuteAngle = (float)(((_clockSeconds / 60.0) % 60.0) / 60.0) * TwoPi;
        float hourAngle = (float)(((_clockSeconds / 3600.0) % 12.0) / 12.0) * TwoPi;

        _clock.Uniforms.Set("uHourAngle", hourAngle);
        _clock.Uniforms.Set("uMinuteAngle", minuteAngle);
        _clock.Uniforms.Set("uSecondAngle", secondAngle);

        _clock.Uniforms.Set("uDialColor", _dialColor.Value);
        _clock.Uniforms.Set("uMarkColor", _markColor.Value);
        _clock.Uniforms.Set("uRimColor", _rimColor.Value);
        _clock.Uniforms.Set("uAccentColor", _accentColor.Value);
        _clock.Uniforms.Set("uNightMix", _nightMix.Scalar);
    }

    private (int Hour, int Minute, int Second) CurrentHms()
    {
        int total = (int)Math.Floor(_clockSeconds) % 86400;
        if (total < 0) total += 86400;
        return (total / 3600, (total % 3600) / 60, total % 60);
    }

    public override IEnumerable<string> Describe()
    {
        foreach (string line in base.Describe()) yield return line;
        (int h, int m, int s) = CurrentHms();
        yield return $"Ora ceasului   : {h:00}:{m:00}:{s:00}";
        yield return $"Temă           : {(_isNight ? "noapte" : "zi")} (Space)";
    }
}


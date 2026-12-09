// Varianta A: o scenă de noapte
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace Egc;

/// <summary>
/// Tema acasă – Varianta A: o piațetă noaptea, cu trei tipuri de lumină calculate în fragment shader (night.frag):
///   1. luna: lumină direcțională slabă și albăstruie;
///   2. 4 felinare: lumini punctiforme cu atenuare, trimise ca tablouri de uniforme (uLampPos[4], uLampPower[4]),
///      care se aprind și se sting lin, pe rând, cu tasta Space (Tween), și pâlpâie ușor (bonus);
///   3. lanterna: lumină spot legată de cameră, pornire/oprire lină cu tasta Z (Tween).
/// Bonus: ferestrele caselor au emisie proprie (uEmission), comutabilă lin cu tasta C.
/// </summary>
public sealed class NightScene : Scene
{
    private const int LampCount = 4;

    private const string ToggleLamps = "felinarele: aprinde / stinge pe rând";
    private const string ToggleFlashlight = "lanterna: pornită / oprită";
    private const string ToggleWindows = "ferestrele: aprinse / stinse";

    private static readonly Vector3[] LampBases =
    {
        new(-3.8f, 0.0f, -2.6f),
        new( 3.8f, 0.0f, -2.6f),
        new(-3.8f, 0.0f,  3.2f),
        new( 3.8f, 0.0f,  3.2f),
    };

    private static readonly Vector3 LampColor = new(1.0f, 0.78f, 0.42f);
    private static readonly Vector3 WindowEmission = new(0.95f, 0.76f, 0.34f);

    private Material _night = null!;
    private Material _window = null!;

    private readonly SceneObject[] _bulbs = new SceneObject[LampCount];
    private readonly Vector3[] _lampPositions = new Vector3[LampCount];
    private readonly float[] _lampPowers = new float[LampCount];
    private readonly Tween[] _lampTweens = new Tween[LampCount];
    private readonly float[] _lampDelays = new float[LampCount];

    private Tween _spotTween = null!;
    private Tween _windowTween = null!;

    private bool _lampsOn = true;
    private bool _spotOn = true;
    private bool _windowsOn = true;
    private float _elapsed;

    public override string Name => "piațetă noaptea";

    public override IEnumerable<string> ActionNames => new[] { ToggleLamps, ToggleFlashlight, ToggleWindows };

    public override string Status =>
        $"felinare: {(_lampsOn ? "aprinse" : "stinse")} | lanternă: {(_spotOn ? "pornită" : "oprită")}";

    protected override void Load(Input input)
    {
        CameraPosition = new Vector3(0.0f, 6.4f, 13.8f);
        CameraTarget = new Vector3(0.0f, 1.4f, 0.0f);

        input.Bind(ToggleLamps, Keys.Space);
        input.Bind(ToggleFlashlight, Keys.Z);
        input.Bind(ToggleWindows, Keys.C);

        // --- Materialele scenei (toate uniformele stau pe materiale, fără a polua frame-ul comun) ---
        _night = AddMaterial("noapte", "phong.vert", "night.frag")
            .Param("uMoonStrength", 0.0f, 1.0f, 0.25f)
            .Param("uKs", 0.0f, 1.5f, 0.55f)
            .Param("uShininess", 2.0f, 128.0f, 32.0f)
            .Param("uSpotAngle", 5.0f, 45.0f, 18.0f);

        _window = AddMaterial("ferestre", "phong.vert", "night.frag");

        _night.Uniforms.Set("uAmbient", new Vector3(0.04f, 0.05f, 0.09f));
        _night.Uniforms.Set("uMoonDir", Vector3.Normalize(new Vector3(-0.45f, -0.85f, -0.35f)));
        _night.Uniforms.Set("uMoonColor", new Vector3(0.55f, 0.68f, 1.0f));
        _night.Uniforms.Set("uLampColor", LampColor);
        _night.Uniforms.Set("uEmission", Vector3.Zero);

        // --- Forme geometrice refolosite -------------------------------------------------------
        Mesh floorMesh = AddMesh(Shapes.Quad(24.0f, 20.0f));
        Mesh cubeMesh = AddMesh(Shapes.Cube());
        Mesh pedestalMesh = AddMesh(Shapes.Cylinder(0.42f, 1.1f, 24));
        Mesh plinthMesh = AddMesh(Shapes.Cylinder(2.7f, 0.14f, 32));
        Mesh basinMesh = AddMesh(Shapes.Torus(1.85f, 0.20f, 36, 16));
        Mesh domeMesh = AddMesh(Shapes.Sphere(0.55f, 32, 16));
        Mesh postBaseMesh = AddMesh(Shapes.Cylinder(0.18f, 0.25f, 16));
        Mesh postMesh = AddMesh(Shapes.Cylinder(0.07f, 2.8f, 12));
        Mesh lampCapMesh = AddMesh(Shapes.Cylinder(0.24f, 0.10f, 16));
        Mesh bulbMesh = AddMesh(Shapes.Sphere(0.16f, 16, 8));
        Mesh trunkMesh = AddMesh(Shapes.Cylinder(0.14f, 1.4f, 12));
        Mesh foliageMesh = AddMesh(Shapes.Sphere(0.85f, 20, 12));

        // --- Pavaj și fântână centrală ---------------------------------------------------------
        SceneObject ground = AddObject("pavaj", floorMesh, _night);
        ground.Transform.Rotation = new Vector3(-90.0f, 0.0f, 0.0f);
        ground.Tint = new Color4(0.36f, 0.38f, 0.43f, 1.0f);
        ground.ShowNormals = false;

        SceneObject plazaDisk = AddObject("platformă", plinthMesh, _night);
        plazaDisk.Transform.Position = new Vector3(0.0f, 0.07f, 0.0f);
        plazaDisk.Tint = new Color4(0.52f, 0.50f, 0.47f, 1.0f);

        SceneObject basin = AddObject("bazin fântână", basinMesh, _night);
        basin.Transform.Position = new Vector3(0.0f, 0.24f, 0.0f);
        basin.Tint = new Color4(0.58f, 0.56f, 0.52f, 1.0f);

        SceneObject pedestal = AddObject("piedestal", pedestalMesh, _night);
        pedestal.Transform.Position = new Vector3(0.0f, 0.65f, 0.0f);
        pedestal.Tint = new Color4(0.60f, 0.58f, 0.54f, 1.0f);

        // Obiect scalat NEUNIFORM care testează uNormalMatrix.
        SceneObject sculpture = AddObject("sculptură", domeMesh, _night);
        sculpture.Transform.Position = new Vector3(0.0f, 1.45f, 0.0f);
        sculpture.Transform.Scale = new Vector3(1.5f, 0.55f, 1.5f);
        sculpture.Transform.Rotation = new Vector3(18.0f, 0.0f, 0.0f);
        sculpture.Spin = new Vector3(0.0f, 20.0f, 0.0f);
        sculpture.Tint = new Color4(0.75f, 0.65f, 0.45f, 1.0f);

        // --- Bănci în piațetă (cuburi scalate neuniform) ---------------------------------------
        AddBench(cubeMesh, new Vector3(0.0f, 0.0f, 3.6f), 0.0f);
        AddBench(cubeMesh, new Vector3(0.0f, 0.0f, -3.6f), 180.0f);

        // --- Case în jurul piațetei, cu acoperiș și ferestre luminate ---------------------------
        AddHouse(cubeMesh, new Vector3(-6.2f, 0.0f, -5.2f), new Vector3(4.2f, 3.6f, 3.4f),
                 new Color4(0.62f, 0.54f, 0.46f, 1.0f), new Color4(0.45f, 0.22f, 0.18f, 1.0f), windowFaceZ: true);
        AddHouse(cubeMesh, new Vector3(6.0f, 0.0f, -5.4f), new Vector3(4.6f, 4.4f, 3.6f),
                 new Color4(0.52f, 0.55f, 0.60f, 1.0f), new Color4(0.32f, 0.24f, 0.22f, 1.0f), windowFaceZ: true);
        AddHouse(cubeMesh, new Vector3(-7.8f, 0.0f, 1.6f), new Vector3(3.2f, 3.0f, 4.4f),
                 new Color4(0.58f, 0.50f, 0.44f, 1.0f), new Color4(0.42f, 0.24f, 0.18f, 1.0f), windowFaceZ: false, faceSign: 1.0f);
        AddHouse(cubeMesh, new Vector3(7.8f, 0.0f, 1.8f), new Vector3(3.2f, 3.3f, 4.2f),
                 new Color4(0.50f, 0.54f, 0.50f, 1.0f), new Color4(0.38f, 0.22f, 0.20f, 1.0f), windowFaceZ: false, faceSign: -1.0f);

        // --- Copaci decorativi (scalare neuniformă pe coroană) ---------------------------------
        AddTree(trunkMesh, foliageMesh, new Vector3(-2.6f, 0.0f, -6.4f));
        AddTree(trunkMesh, foliageMesh, new Vector3(2.4f, 0.0f, -6.4f));

        // --- Cele 4 felinare -------------------------------------------------------------------
        for (int i = 0; i < LampCount; i++)
        {
            Vector3 b = LampBases[i];
            var iron = new Color4(0.20f, 0.22f, 0.25f, 1.0f);

            SceneObject postBase = AddObject($"bază felinar {i + 1}", postBaseMesh, _night);
            postBase.Transform.Position = b + new Vector3(0.0f, 0.125f, 0.0f);
            postBase.Tint = iron;

            SceneObject post = AddObject($"stâlp felinar {i + 1}", postMesh, _night);
            post.Transform.Position = b + new Vector3(0.0f, 1.55f, 0.0f);
            post.Tint = iron;

            SceneObject cap = AddObject($"capac felinar {i + 1}", lampCapMesh, _night);
            cap.Transform.Position = b + new Vector3(0.0f, 3.20f, 0.0f);
            cap.Tint = iron;

            Vector3 bulbPos = b + new Vector3(0.0f, 3.00f, 0.0f);
            _lampPositions[i] = bulbPos;
            _night.Uniforms.Set($"uLampPos[{i}]", bulbPos);

            // Becul este desenat fără lumină (Basic), iar culoarea lui urmărește intensitatea.
            _bulbs[i] = AddObject($"bec felinar {i + 1}", bulbMesh);
            _bulbs[i].Transform.Position = bulbPos;
            _bulbs[i].ShowNormals = false;

            _lampTweens[i] = Tween.Float(1.0f, 1.0f, 0.6f, Easing.EaseInOut);
        }

        _spotTween = Tween.Float(1.0f, 1.0f, 0.35f, Easing.EaseInOut);
        _windowTween = Tween.Float(1.0f, 1.0f, 0.6f, Easing.EaseInOut);

        SyncLightingUniforms();
    }

    private void AddBench(Mesh cubeMesh, Vector3 pos, float yawDeg)
    {
        var wood = new Color4(0.45f, 0.30f, 0.18f, 1.0f);
        var legColor = new Color4(0.22f, 0.22f, 0.24f, 1.0f);

        SceneObject seat = AddObject("bancă șezut", cubeMesh, _night);
        seat.Transform.Position = pos + new Vector3(0.0f, 0.42f, 0.0f);
        seat.Transform.Scale = new Vector3(1.8f, 0.12f, 0.52f);
        seat.Transform.Rotation = new Vector3(0.0f, yawDeg, 0.0f);
        seat.Tint = wood;

        foreach (float offset in new[] { -0.7f, 0.7f })
        {
            SceneObject leg = AddObject("picior bancă", cubeMesh, _night);
            leg.Transform.Position = pos + new Vector3(offset, 0.18f, 0.0f);
            leg.Transform.Scale = new Vector3(0.14f, 0.36f, 0.44f);
            leg.Transform.Rotation = new Vector3(0.0f, yawDeg, 0.0f);
            leg.Tint = legColor;
        }
    }

    private void AddHouse(Mesh cubeMesh, Vector3 basePos, Vector3 size, Color4 wallColor, Color4 roofColor,
                          bool windowFaceZ, float faceSign = 1.0f)
    {
        SceneObject wall = AddObject("casă", cubeMesh, _night);
        wall.Transform.Position = basePos + new Vector3(0.0f, size.Y * 0.5f, 0.0f);
        wall.Transform.Scale = size;
        wall.Tint = wallColor;

        SceneObject roof = AddObject("acoperiș", cubeMesh, _night);
        roof.Transform.Position = basePos + new Vector3(0.0f, size.Y + 0.22f, 0.0f);
        roof.Transform.Scale = new Vector3(size.X + 0.4f, 0.44f, size.Z + 0.4f);
        roof.Tint = roofColor;

        // Ferestre luminate (emisie proprie prin materialul _window)
        var winTint = new Color4(0.98f, 0.85f, 0.50f, 1.0f);
        foreach (float lateral in new[] { -0.95f, 0.95f })
        {
            SceneObject win = AddObject("fereastră", cubeMesh, _window);
            if (windowFaceZ)
            {
                win.Transform.Position = basePos + new Vector3(lateral, size.Y * 0.55f, faceSign * (size.Z * 0.5f + 0.02f));
                win.Transform.Scale = new Vector3(0.75f, 0.85f, 0.06f);
            }
            else
            {
                win.Transform.Position = basePos + new Vector3(faceSign * (size.X * 0.5f + 0.02f), size.Y * 0.55f, lateral);
                win.Transform.Scale = new Vector3(0.06f, 0.85f, 0.75f);
            }
            win.Tint = winTint;
        }
    }

    private void AddTree(Mesh trunkMesh, Mesh foliageMesh, Vector3 pos)
    {
        SceneObject trunk = AddObject("trunchi", trunkMesh, _night);
        trunk.Transform.Position = pos + new Vector3(0.0f, 0.7f, 0.0f);
        trunk.Tint = new Color4(0.35f, 0.24f, 0.15f, 1.0f);

        SceneObject crown = AddObject("coroană copac", foliageMesh, _night);
        crown.Transform.Position = pos + new Vector3(0.0f, 2.15f, 0.0f);
        crown.Transform.Scale = new Vector3(0.95f, 1.45f, 0.95f);   // scalare neuniformă
        crown.Tint = new Color4(0.22f, 0.42f, 0.24f, 1.0f);
    }

    public override void Update(float dt, Input input)
    {
        base.Update(dt, input);
        _elapsed += dt;

        if (input.WasPressed(ToggleLamps))
        {
            _lampsOn = !_lampsOn;
            for (int i = 0; i < LampCount; i++)
            {
                _lampDelays[i] = i * 0.35f;
                _lampTweens[i].GoTo(_lampsOn ? 1.0f : 0.0f, 0.6f);
            }
            ConsolePanel.PrintMessage($"felinarele: se {(_lampsOn ? "aprind" : "sting")} pe rând");
        }

        if (input.WasPressed(ToggleFlashlight))
        {
            _spotOn = !_spotOn;
            _spotTween.GoTo(_spotOn ? 1.0f : 0.0f, 0.35f);
            ConsolePanel.PrintMessage($"lanterna: {(_spotOn ? "pornită" : "oprită")}");
        }

        if (input.WasPressed(ToggleWindows))
        {
            _windowsOn = !_windowsOn;
            _windowTween.GoTo(_windowsOn ? 1.0f : 0.0f, 0.6f);
            ConsolePanel.PrintMessage($"ferestrele: {(_windowsOn ? "aprinse" : "stinse")}");
        }

        for (int i = 0; i < LampCount; i++)
        {
            if (_lampDelays[i] > 0.0f)
            {
                _lampDelays[i] = MathF.Max(0.0f, _lampDelays[i] - dt);
            }
            else
            {
                _lampTweens[i].Update(dt);
            }
        }
        _spotTween.Update(dt);
        _windowTween.Update(dt);

        SyncLightingUniforms();
    }

    private void SyncLightingUniforms()
    {
        for (int i = 0; i < LampCount; i++)
        {
            // Bonus: pâlpâire ușoară, cu frecvență și fază diferite pentru fiecare felinar.
            float flicker = 1.0f
                          + 0.07f * MathF.Sin(_elapsed * (5.3f + i * 1.7f) + i * 2.1f)
                          + 0.04f * MathF.Sin(_elapsed * (11.1f + i * 2.3f));
            float power = _lampTweens[i].Scalar * flicker;
            _lampPowers[i] = power;
            _night.Uniforms.Set($"uLampPower[{i}]", power);

            Vector3 bulbRgb = Vector3.Lerp(new Vector3(0.12f, 0.12f, 0.15f), LampColor, Math.Clamp(power, 0.0f, 1.15f));
            _bulbs[i].Tint = new Color4(bulbRgb.X, bulbRgb.Y, bulbRgb.Z, 1.0f);
        }

        Vector3 spotDir = Vector3.Normalize(Camera.Target - Camera.Position);
        _night.Uniforms.Set("uSpotPos", Camera.Position);
        _night.Uniforms.Set("uSpotDir", spotDir);
        _night.Uniforms.Set("uSpotPower", _spotTween.Scalar);

        // Copiem uniformele comune de iluminare și pe materialul ferestrelor (care adaugă uEmission).
        foreach (string key in new[] { "uAmbient", "uMoonDir", "uMoonColor", "uLampColor", "uSpotPos", "uSpotDir" })
        {
            _window.Uniforms.Set(key, _night.Uniforms.Get<Vector3>(key));
        }
        foreach (string key in new[] { "uMoonStrength", "uSpotPower", "uSpotAngle", "uKs", "uShininess" })
        {
            _window.Uniforms.Set(key, _night.Uniforms.Get<float>(key));
        }
        for (int i = 0; i < LampCount; i++)
        {
            _window.Uniforms.Set($"uLampPos[{i}]", _lampPositions[i]);
            _window.Uniforms.Set($"uLampPower[{i}]", _lampPowers[i]);
        }
        _window.Uniforms.Set("uEmission", WindowEmission * _windowTween.Scalar);
    }

    public override IEnumerable<string> Describe()
    {
        yield return $"Obiecte        : {Objects.Count}   materiale: {Materials.Count}";
        yield return $"Luna           : intensitate {_night.Uniforms.Get<float>("uMoonStrength"):0.00} (lumină direcțională)";
        string powers = string.Join(", ", _lampPowers.Select(p => $"{p:0.00}"));
        yield return $"Felinare       : {(_lampsOn ? "aprinse" : "stinse")}   intensități: [{powers}]";
        yield return $"Lanternă       : {(_spotOn ? "pornită" : "oprită")}   putere {_spotTween.Scalar:0.00}, unghi {_night.Uniforms.Get<float>("uSpotAngle"):0}°";
        yield return $"Ferestre       : {(_windowsOn ? "aprinse" : "stinse")}   emisie {_windowTween.Scalar:0.00}";
    }
}

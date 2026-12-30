using System.Numerics;
using Raylib_cs;

namespace Blackjack21.Graphics;

public sealed class LightingShader : IDisposable
{
    public Shader Shader { get; }
    private readonly int _locViewPos;
    private readonly int _locLampPos;
    private readonly int _locLampIntensity;
    private readonly int _locTime;
    private readonly int _locDanger;
    private readonly int _locBlackout;
    private readonly int _locLightning;
    private readonly int _locHorror;

    private const string VertexShader = """
        #version 330
        in vec3 vertexPosition;
        in vec2 vertexTexCoord;
        in vec3 vertexNormal;
        in vec4 vertexColor;

        uniform mat4 mvp;
        uniform mat4 matModel;

        out vec3 fragPosition;
        out vec2 fragTexCoord;
        out vec4 fragColor;
        out vec3 fragNormal;

        void main()
        {
            fragPosition = vec3(matModel * vec4(vertexPosition, 1.0));
            fragTexCoord = vertexTexCoord;
            fragColor = vertexColor;
            vec3 n = mat3(transpose(inverse(matModel))) * vertexNormal;
            fragNormal = length(n) > 0.0001 ? normalize(n) : vec3(0.0, 1.0, 0.0);
            gl_Position = mvp * vec4(vertexPosition, 1.0);
        }
        """;

    private const string FragmentShader = """
        #version 330
        in vec3 fragPosition;
        in vec2 fragTexCoord;
        in vec4 fragColor;
        in vec3 fragNormal;

        uniform sampler2D texture0;
        uniform vec4 colDiffuse;
        uniform vec3 viewPos;
        uniform vec3 lampPos;
        uniform float lampIntensity;
        uniform float uTime;
        uniform float uDanger;
        uniform float uBlackout;
        uniform float uLightning;
        uniform float uHorror;

        out vec4 finalColor;

        void main()
        {
            vec4 texelColor = texture(texture0, fragTexCoord);
            vec4 baseColor = texelColor * colDiffuse * fragColor;
            vec3 N = normalize(fragNormal);
            vec3 vRaw = viewPos - fragPosition;
            vec3 V = length(vRaw) > 0.0001 ? normalize(vRaw) : vec3(0.0, 0.0, 1.0);

            float h = clamp(uHorror, 0.0, 1.0);
            float blackMul = mix(1.0, 0.08, clamp(uBlackout, 0.0, 1.0));

            // Ambiente hemisferico (classico vs escuro de terror)
            float hemi = N.y * 0.5 + 0.5;
            vec3 ambClassic = mix(vec3(0.14, 0.13, 0.15), vec3(0.28, 0.27, 0.30), hemi);
            vec3 ambHorror  = mix(vec3(0.048, 0.054, 0.068), vec3(0.105, 0.112, 0.135), hemi);
            vec3 ambient = mix(ambClassic, ambHorror, h) * mix(1.0, 0.38, clamp(uBlackout, 0.0, 1.0));

            // Lampada pendente balancando levemente no modo terror
            vec3 sway = vec3(sin(uTime * 0.85) * 0.055, 0.0, cos(uTime * 0.62) * 0.032) * h;
            vec3 sLampPos = lampPos + sway;
            vec3 lVec = sLampPos - fragPosition;
            float lDist = length(lVec);
            vec3 L = lVec / max(lDist, 0.001);

            vec3 lampAim = normalize(mix(vec3(0.0, -1.0, 0.0), vec3(-sin(uTime * 0.85) * 0.06, -1.0, -cos(uTime * 0.62) * 0.04), h));
            float spotCos = dot(-L, lampAim);
            float coneClassic = smoothstep(0.18, 0.72, spotCos);
            float coneHorror  = smoothstep(0.36, 0.86, spotCos);
            float cone = mix(coneClassic, coneHorror, h);

            float attClassic = 1.0 / (1.0 + 0.18 * lDist + 0.08 * lDist * lDist);
            float attHorror  = 1.0 / (1.0 + 0.28 * lDist + 0.18 * lDist * lDist);
            float att = mix(attClassic, attHorror, h);

            float diff1 = max(dot(N, L), 0.0);
            vec3 H1 = normalize(L + V);
            float spec1 = pow(max(dot(N, H1), 0.0), mix(28.0, 42.0, h)) * mix(0.28, 0.36, h);

            vec3 lampTint = mix(vec3(1.0, 0.88, 0.68), vec3(1.0, 0.76, 0.46), h);
            lampTint = mix(lampTint, vec3(1.0, 0.34, 0.24), clamp(uDanger * 0.42 * h, 0.0, 0.42));
            vec3 lampCol = lampTint * lampIntensity * mix(0.28 + 0.72 * cone, 0.06 + 0.94 * cone, h) * att * blackMul;

            // Luar frio + relampago ocasional vindo da janela a esquerda
            vec3 wPos = vec3(-2.85, 1.66, 0.0);
            vec3 wVec = wPos - fragPosition;
            float wDist = length(wVec);
            vec3 Lw = wVec / max(wDist, 0.001);
            float wAtt = 1.0 / (1.0 + 0.22 * wDist + 0.05 * wDist * wDist);
            float diff2 = max(dot(N, Lw), 0.0);
            vec3 winBase = mix(vec3(0.45, 0.64, 0.96) * 0.85, vec3(0.24, 0.42, 0.68) * (0.65 + uLightning * 3.1), h);
            vec3 winCol = winBase * wAtt * mix(1.0, 0.55, clamp(uBlackout, 0.0, 1.0));

            // Luz vermelha sinistra irradiando da cabeca/olhos do KAI-21 (fica acesa no apagao!)
            vec3 rPos = vec3(0.0, 1.15, -0.76);
            vec3 rVec = rPos - fragPosition;
            float rDist = length(rVec);
            vec3 Lr = rVec / max(rDist, 0.001);
            float rAtt = 1.0 / (1.0 + 1.8 * rDist + 2.8 * rDist * rDist);
            float diffR = max(dot(N, Lr), 0.0);
            float rPulse = 0.85 + 0.15 * sin(uTime * 4.5);
            vec3 robotGlow = vec3(1.0, 0.08, 0.10) * (0.28 + 1.45 * uDanger) * rPulse * rAtt * h;

            // Fresnel rim frio para destacar silhuetas no escuro
            float fresnel = pow(max(1.0 - max(dot(N, V), 0.0), 0.0), 3.2);
            vec3 rimCol = mix(vec3(0.10, 0.18, 0.28), vec3(0.42, 0.05, 0.07), uDanger) * fresnel * 0.24 * h;

            // Piso emissivo para LEDs/lampada/janela
            float luma = dot(baseColor.rgb, vec3(0.299, 0.587, 0.114));
            float selfLit = smoothstep(0.74, 0.97, luma) * mix(0.22, 0.34, h);

            vec3 lit = baseColor.rgb * (ambient + lampCol * diff1 + winCol * diff2 + robotGlow * diffR + selfLit)
                     + lampCol * spec1 + rimCol;

            // Neblina exponencial escura nas paredes do fundo
            if (h > 0.01)
            {
                float camDist = length(vRaw);
                float fogDensity = (0.19 + uDanger * 0.08) * h;
                float fogFactor = clamp(1.0 - exp(-pow(camDist * fogDensity, 2.0)), 0.0, 0.92);
                vec3 fogCol = mix(vec3(0.014, 0.019, 0.030), vec3(0.055, 0.010, 0.015), uDanger * 0.65);
                lit = mix(lit, fogCol, fogFactor);
            }

            // ACES-like suave no modo terror para manter pretos fundos sem estourar o centro
            vec3 aces = (lit * (2.51 * lit + 0.03)) / (lit * (2.43 * lit + 0.59) + 0.14);
            lit = mix(lit, aces, h * 0.72);

            finalColor = vec4(clamp(lit, 0.0, 1.0), baseColor.a);
        }
        """;

    public LightingShader()
    {
        Shader = Raylib.LoadShaderFromMemory(VertexShader, FragmentShader);
        _locViewPos = Raylib.GetShaderLocation(Shader, "viewPos");
        _locLampPos = Raylib.GetShaderLocation(Shader, "lampPos");
        _locLampIntensity = Raylib.GetShaderLocation(Shader, "lampIntensity");
        _locTime = Raylib.GetShaderLocation(Shader, "uTime");
        _locDanger = Raylib.GetShaderLocation(Shader, "uDanger");
        _locBlackout = Raylib.GetShaderLocation(Shader, "uBlackout");
        _locLightning = Raylib.GetShaderLocation(Shader, "uLightning");
        _locHorror = Raylib.GetShaderLocation(Shader, "uHorror");
    }

    public void UpdateFrame(
        Vector3 viewPos,
        Vector3 lampPos,
        float intensity,
        float time = 0f,
        float danger = 0f,
        float blackout = 0f,
        float lightning = 0f,
        float horror = 0f)
    {
        if (Shader.Id == 0) return;
        if (_locViewPos >= 0) Raylib.SetShaderValue(Shader, _locViewPos, viewPos, ShaderUniformDataType.Vec3);
        if (_locLampPos >= 0) Raylib.SetShaderValue(Shader, _locLampPos, lampPos, ShaderUniformDataType.Vec3);
        if (_locLampIntensity >= 0) Raylib.SetShaderValue(Shader, _locLampIntensity, intensity, ShaderUniformDataType.Float);
        if (_locTime >= 0) Raylib.SetShaderValue(Shader, _locTime, time, ShaderUniformDataType.Float);
        if (_locDanger >= 0) Raylib.SetShaderValue(Shader, _locDanger, danger, ShaderUniformDataType.Float);
        if (_locBlackout >= 0) Raylib.SetShaderValue(Shader, _locBlackout, blackout, ShaderUniformDataType.Float);
        if (_locLightning >= 0) Raylib.SetShaderValue(Shader, _locLightning, lightning, ShaderUniformDataType.Float);
        if (_locHorror >= 0) Raylib.SetShaderValue(Shader, _locHorror, horror, ShaderUniformDataType.Float);
    }

    public void Dispose()
    {
        if (Shader.Id != 0)
            Raylib.UnloadShader(Shader);
    }
}
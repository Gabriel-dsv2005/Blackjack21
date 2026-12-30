using System.Numerics;
using Raylib_cs;

namespace Blackjack21.Graphics;

public sealed class HorrorPostShader : IDisposable
{
    public Shader Shader { get; }
    private RenderTexture2D _rt;

    private readonly int _locTime;
    private readonly int _locDanger;
    private readonly int _locBlackout;
    private readonly int _locGlitch;
    private readonly int _locHeartbeat;
    private readonly int _locHorror;
    private readonly int _locKillFlash;

    private const string VertexShader = """
        #version 330
        in vec3 vertexPosition;
        in vec2 vertexTexCoord;
        in vec4 vertexColor;

        uniform mat4 mvp;

        out vec2 fragTexCoord;
        out vec4 fragColor;

        void main()
        {
            fragTexCoord = vertexTexCoord;
            fragColor = vertexColor;
            gl_Position = mvp * vec4(vertexPosition, 1.0);
        }
        """;

    private const string FragmentShader = """
        #version 330
        in vec2 fragTexCoord;
        in vec4 fragColor;

        uniform sampler2D texture0;
        uniform float uTime;
        uniform float uDanger;
        uniform float uBlackout;
        uniform float uGlitch;
        uniform float uHeartbeat;
        uniform float uHorror;
        uniform float uKillFlash;

        out vec4 finalColor;

        float hash(vec2 p)
        {
            return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453123);
        }

        void main()
        {
            vec2 uv = fragTexCoord;
            vec2 centered = uv - vec2(0.5);
            float dist = length(centered);

            // Micro rasgo horizontal quando a luz/energia falha
            if (uGlitch > 0.01 && uHorror > 0.01)
            {
                float row = floor(uv.y * 92.0);
                float band = hash(vec2(row, floor(uTime * 22.0)));
                if (band > 0.86)
                    uv.x += (band - 0.93) * 0.22 * uGlitch * min(uHorror, 1.2);
            }

            // Aberracao cromatica sutil nas bordas
            float caAmt = (0.0008 + uDanger * 0.0024 + uGlitch * 0.0085) * dist * uHorror;
            vec2 dir = dist > 0.0001 ? centered / dist : vec2(0.0);

            vec3 col;
            col.r = texture(texture0, clamp(uv + dir * caAmt, 0.001, 0.999)).r;
            col.g = texture(texture0, clamp(uv, 0.001, 0.999)).g;
            col.b = texture(texture0, clamp(uv - dir * caAmt, 0.001, 0.999)).b;

            // Dessaturacao fria e contraste de terror
            float luma = dot(col, vec3(0.299, 0.587, 0.114));
            float desat = clamp((0.18 + uDanger * 0.26) * uHorror, 0.0, 0.56);
            col = mix(col, vec3(luma) * vec3(0.92, 0.98, 1.06), desat);
            col = mix(col, smoothstep(0.0, 1.0, col), clamp(0.26 * uHorror, 0.0, 0.42));

            // Apagao sincronizado com a lampada, preservando olhos vermelhos do KAI-21
            float redPeak = smoothstep(0.42, 0.86, col.r - max(col.g, col.b) * 0.65);
            float blackMul = mix(1.0, 0.14, clamp(uBlackout, 0.0, 1.0));
            col = mix(col * blackMul, col, redPeak * 0.94);

            // Vinheta atmosferica
            float vigBase = clamp(0.56 * uHorror, 0.0, 0.86);
            float vig = smoothstep(0.96 - uDanger * 0.18, 0.22, dist);
            col *= mix(1.0 - vigBase, 1.0, vig);

            // Scanlines leves de camera antiga
            float scan = sin(uv.y * 540.0) * 0.020 * clamp(uHorror, 0.0, 1.4) * (0.6 + uGlitch * 1.3);
            col -= scan;

            // Grao de filme animado
            float grain = hash(uv * 640.0 + vec2(fract(uTime * 17.3) * 100.0, fract(uTime * 9.7) * 100.0)) - 0.5;
            col += grain * (0.026 + uDanger * 0.024 + uGlitch * 0.045) * clamp(uHorror, 0.0, 1.4);

            // Borda vermelha pulsando com o batimento quando ha perigo
            float edge = smoothstep(0.32, 0.92, dist);
            float blood = edge * clamp(uDanger * (0.28 + 0.55 * uHeartbeat) + uKillFlash * 0.95, 0.0, 1.0) * clamp(uHorror, 0.0, 1.2);
            col = mix(col, vec3(0.55, 0.02, 0.03), blood * 0.78);

            // Flash carmesim reservado para a animacao de morte (Etapa 3)
            if (uKillFlash > 0.01)
                col = mix(col, vec3(0.85, 0.02, 0.02), clamp(uKillFlash * 0.55, 0.0, 0.85));

            finalColor = vec4(clamp(col, 0.0, 1.0), 1.0);
        }
        """;

    public HorrorPostShader()
    {
        Shader = Raylib.LoadShaderFromMemory(VertexShader, FragmentShader);
        _locTime = Raylib.GetShaderLocation(Shader, "uTime");
        _locDanger = Raylib.GetShaderLocation(Shader, "uDanger");
        _locBlackout = Raylib.GetShaderLocation(Shader, "uBlackout");
        _locGlitch = Raylib.GetShaderLocation(Shader, "uGlitch");
        _locHeartbeat = Raylib.GetShaderLocation(Shader, "uHeartbeat");
        _locHorror = Raylib.GetShaderLocation(Shader, "uHorror");
        _locKillFlash = Raylib.GetShaderLocation(Shader, "uKillFlash");
    }

    public void BeginScene(int width, int height, Color clearColor)
    {
        int w = Math.Max(1, width);
        int h = Math.Max(1, height);
        if (_rt.Id == 0 || _rt.Texture.Width != w || _rt.Texture.Height != h)
        {
            if (_rt.Id != 0) Raylib.UnloadRenderTexture(_rt);
            _rt = Raylib.LoadRenderTexture(w, h);
            Raylib.SetTextureFilter(_rt.Texture, TextureFilter.Bilinear);
        }

        Raylib.BeginTextureMode(_rt);
        Raylib.ClearBackground(clearColor);
    }

    public void EndSceneAndDraw(int width, int height, HorrorAtmosphere atmo)
    {
        Raylib.EndTextureMode();
        Raylib.ClearBackground(atmo.VoidBg);

        var src = new Rectangle(0, 0, _rt.Texture.Width, -_rt.Texture.Height);
        var dst = new Rectangle(0, 0, width, height);

        if (Shader.Id != 0 && atmo.Mode != HorrorMode.Classic)
        {
            if (_locTime >= 0) Raylib.SetShaderValue(Shader, _locTime, atmo.Time, ShaderUniformDataType.Float);
            if (_locDanger >= 0) Raylib.SetShaderValue(Shader, _locDanger, atmo.Danger, ShaderUniformDataType.Float);
            if (_locBlackout >= 0) Raylib.SetShaderValue(Shader, _locBlackout, atmo.Blackout, ShaderUniformDataType.Float);
            if (_locGlitch >= 0) Raylib.SetShaderValue(Shader, _locGlitch, atmo.Glitch, ShaderUniformDataType.Float);
            if (_locHeartbeat >= 0) Raylib.SetShaderValue(Shader, _locHeartbeat, atmo.Heartbeat, ShaderUniformDataType.Float);
            if (_locHorror >= 0) Raylib.SetShaderValue(Shader, _locHorror, atmo.HorrorFactor, ShaderUniformDataType.Float);
            if (_locKillFlash >= 0) Raylib.SetShaderValue(Shader, _locKillFlash, atmo.KillFlash, ShaderUniformDataType.Float);

            Raylib.BeginShaderMode(Shader);
            Raylib.DrawTexturePro(_rt.Texture, src, dst, Vector2.Zero, 0f, Color.White);
            Raylib.EndShaderMode();
        }
        else
        {
            Raylib.DrawTexturePro(_rt.Texture, src, dst, Vector2.Zero, 0f, Color.White);
        }
    }

    public void Dispose()
    {
        if (_rt.Id != 0)
            Raylib.UnloadRenderTexture(_rt);
        if (Shader.Id != 0)
            Raylib.UnloadShader(Shader);
    }
}
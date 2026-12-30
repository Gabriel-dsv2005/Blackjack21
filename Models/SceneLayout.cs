using System.Numerics;
using System.Text.Json.Serialization;

namespace Blackjack21.Models;

public sealed class SceneLayout
{
    [JsonPropertyName("sistema_coordenadas")]
    public string SistemaCoordenadas { get; set; } = "";

    [JsonPropertyName("mesa")]
    public MesaLayout Mesa { get; set; } = new();

    [JsonPropertyName("carta")]
    public CartaLayout Carta { get; set; } = new();

    [JsonPropertyName("ancoras")]
    public AncorasLayout Ancoras { get; set; } = new();

    [JsonPropertyName("cameras")]
    public CamerasLayout Cameras { get; set; } = new();

    public static Vector3 ToVec3(float[]? arr, Vector3 fallback)
    {
        if (arr is null || arr.Length < 3) return fallback;
        return new Vector3(arr[0], arr[1], arr[2]);
    }
}

public sealed class MesaLayout
{
    [JsonPropertyName("feltro_y")]
    public float FeltroY { get; set; } = 0.76f;

    [JsonPropertyName("borda_topo_y")]
    public float BordaTopoY { get; set; } = 0.785f;

    [JsonPropertyName("largura_feltro")]
    public float LarguraFeltro { get; set; } = 1.64f;

    [JsonPropertyName("profundidade_feltro")]
    public float ProfundidadeFeltro { get; set; } = 0.94f;
}

public sealed class CartaLayout
{
    [JsonPropertyName("largura")]
    public float Largura { get; set; } = 0.140f;

    [JsonPropertyName("altura")]
    public float Altura { get; set; } = 0.196f;

    [JsonPropertyName("espessura")]
    public float Espessura { get; set; } = 0.0020f;

    [JsonPropertyName("raio_canto")]
    public float RaioCanto { get; set; } = 0.0085f;

    [JsonPropertyName("espacamento_mao")]
    public float EspacamentoMao { get; set; } = 0.158f;
}

public sealed class AncorasLayout
{
    [JsonPropertyName("baralho_base_raylib")]
    public float[] BaralhoBaseRaylib { get; set; } = [-0.48f, 0.76f, -0.02f];

    [JsonPropertyName("baralho_altura_max")]
    public float BaralhoAlturaMax { get; set; } = 0.084f;

    [JsonPropertyName("descarte_raylib")]
    public float[] DescarteRaylib { get; set; } = [-0.68f, 0.76f, -0.02f];

    [JsonPropertyName("mao_jogador_centro_raylib")]
    public float[] MaoJogadorCentroRaylib { get; set; } = [-0.06f, 0.7612f, 0.26f];

    [JsonPropertyName("mao_jogador2_centro_raylib")]
    public float[]? MaoJogador2CentroRaylib { get; set; }

    [JsonPropertyName("mao_robo_centro_raylib")]
    public float[] MaoRoboCentroRaylib { get; set; } = [0.0f, 0.7612f, -0.26f];

    [JsonPropertyName("robo_pivot_raylib")]
    public float[]? RoboPivotRaylib { get; set; }

    [JsonPropertyName("coringas")]
    public List<JokerSlotLayout> Coringas { get; set; } = [];

    [JsonPropertyName("coringas_p2")]
    public List<JokerSlotLayout>? CoringasP2 { get; set; }
}

public sealed class JokerSlotLayout
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("posicao_raylib")]
    public float[] PosicaoRaylib { get; set; } = [0.21f, 0.855f, 0.01f];

    [JsonPropertyName("rotacao_x_graus")]
    public float RotacaoXGraus { get; set; } = 55.0f;
}

public sealed class CamerasLayout
{
    [JsonPropertyName("mesa")]
    public CameraPresetLayout Mesa { get; set; } = new()
    {
        Posicao = [0.0f, 1.48f, 1.32f],
        Alvo = [0.0f, 0.80f, -0.05f],
        Fov = 45.0f
    };

    [JsonPropertyName("jogador1")]
    public CameraPresetLayout? Jogador1 { get; set; }

    [JsonPropertyName("jogador2")]
    public CameraPresetLayout? Jogador2 { get; set; }

    [JsonPropertyName("robo")]
    public CameraPresetLayout Robo { get; set; } = new()
    {
        Posicao = [0.0f, 1.32f, 1.18f],
        Alvo = [0.0f, 1.12f, -0.90f],
        Fov = 42.0f
    };
}

public sealed class CameraPresetLayout
{
    [JsonPropertyName("posicao")]
    public float[] Posicao { get; set; } = [0.0f, 1.48f, 1.32f];

    [JsonPropertyName("alvo")]
    public float[] Alvo { get; set; } = [0.0f, 0.80f, -0.05f];

    [JsonPropertyName("fov")]
    public float Fov { get; set; } = 45.0f;
}
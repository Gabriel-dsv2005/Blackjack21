using System.Text.Json;
using Blackjack21.Config;
using Blackjack21.Models;
using Raylib_cs;

namespace Blackjack21.Graphics;

public sealed class SceneAssets : IDisposable
{
    public CartasCatalogo Catalogo { get; }
    public SceneLayout Layout { get; }
    public LightingShader Lighting { get; }
    public string SubFolder { get; }

    public Model Sala { get; }
    public Model Mesa { get; }
    public Model Cadeiras { get; }
    public Model Robo { get; }
    public Model Decoracao { get; }
    public Model CartaSlab { get; }
    public Model BaralhoPilha { get; }

    private readonly string _cartasDir;
    private readonly Dictionary<string, Texture2D> _textures = new(StringComparer.OrdinalIgnoreCase);

    public SceneAssets(string subFolder = "")
    {
        SubFolder = subFolder ?? "";
        _cartasDir = GameConfig.ResolveCartasDir();

        string assetsDir = ResolveAssetsDir(SubFolder);
        string jsonCartas = Path.Combine(_cartasDir, "cartas.json");
        string jsonLayout = Path.Combine(assetsDir, "scene_layout.json");

        Catalogo = JsonSerializer.Deserialize<CartasCatalogo>(File.ReadAllText(jsonCartas))
                   ?? throw new InvalidOperationException("Falha ao ler cartas.json");

        Layout = JsonSerializer.Deserialize<SceneLayout>(File.ReadAllText(jsonLayout))
                 ?? throw new InvalidOperationException("Falha ao ler scene_layout.json");

        Lighting = new LightingShader();

        Sala = Raylib.LoadModel(Path.Combine(assetsDir, "sala.glb"));
        Mesa = Raylib.LoadModel(Path.Combine(assetsDir, "mesa.glb"));
        Cadeiras = Raylib.LoadModel(Path.Combine(assetsDir, "cadeiras.glb"));
        Robo = Raylib.LoadModel(Path.Combine(assetsDir, "robo_oponente.glb"));
        Decoracao = Raylib.LoadModel(Path.Combine(assetsDir, "decoracao.glb"));
        CartaSlab = Raylib.LoadModel(Path.Combine(assetsDir, "carta_3d.glb"));
        BaralhoPilha = Raylib.LoadModel(Path.Combine(assetsDir, "baralho_pilha.glb"));

        if (Lighting.Shader.Id != 0)
        {
            ApplyShader(Sala);
            ApplyShader(Mesa);
            ApplyShader(Cadeiras);
            ApplyShader(Robo);
            ApplyShader(Decoracao);
            ApplyShader(BaralhoPilha);
        }
    }

    public static bool SubFolderReady(string subFolder)
    {
        try
        {
            string dir = ResolveAssetsDir(subFolder);
            return File.Exists(Path.Combine(dir, "scene_layout.json")) &&
                   File.Exists(Path.Combine(dir, "sala.glb"));
        }
        catch
        {
            return false;
        }
    }

    public Texture2D GetCardTexture(CartaDto carta)
    {
        if (_textures.TryGetValue(carta.Id, out var cached))
            return cached;

        string fullPath = Path.Combine(_cartasDir, carta.Arquivo.Replace('/', Path.DirectorySeparatorChar));
        var tex = Raylib.LoadTexture(fullPath);
        Raylib.SetTextureFilter(tex, TextureFilter.Bilinear);
        _textures[carta.Id] = tex;
        return tex;
    }

    private void ApplyShader(Model model)
    {
        unsafe
        {
            for (int i = 0; i < model.MaterialCount; i++)
                model.Materials[i].Shader = Lighting.Shader;
        }
    }

    private static string ResolveAssetsDir(string subFolder)
    {
        string rel = string.IsNullOrWhiteSpace(subFolder)
            ? "assets_3d"
            : Path.Combine("assets_3d", subFolder);

        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        for (int i = 0; i < 5 && dir is not null; i++)
        {
            string candidate = Path.Combine(dir.FullName, rel);
            if (Directory.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }

        dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 6 && dir is not null; i++)
        {
            string candidate = Path.Combine(dir.FullName, rel);
            if (Directory.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException($"Pasta {rel} não encontrada.");
    }

    public void Dispose()
    {
        foreach (var tex in _textures.Values)
            Raylib.UnloadTexture(tex);
        _textures.Clear();

        Raylib.UnloadModel(Sala);
        Raylib.UnloadModel(Mesa);
        Raylib.UnloadModel(Cadeiras);
        Raylib.UnloadModel(Robo);
        Raylib.UnloadModel(Decoracao);
        Raylib.UnloadModel(CartaSlab);
        Raylib.UnloadModel(BaralhoPilha);

        Lighting.Dispose();
    }
}
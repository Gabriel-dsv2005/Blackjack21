using System.Text.Json.Serialization;

namespace Blackjack21.Models;

public sealed class CartasCatalogo
{
    [JsonPropertyName("total_cartas")]
    public int TotalCartas { get; set; }

    [JsonPropertyName("dimensoes_padrao")]
    public DimensoesDto? DimensoesPadrao { get; set; }

    [JsonPropertyName("transparente")]
    public bool Transparente { get; set; }

    [JsonPropertyName("cartas")]
    public List<CartaDto> Cartas { get; set; } = [];
}

public sealed class DimensoesDto
{
    [JsonPropertyName("largura")]
    public int Largura { get; set; }

    [JsonPropertyName("altura")]
    public int Altura { get; set; }
}

public sealed class OrigemDto
{
    [JsonPropertyName("scan")]
    public string Scan { get; set; } = "";

    [JsonPropertyName("linha")]
    public int Linha { get; set; }

    [JsonPropertyName("coluna")]
    public int Coluna { get; set; }

    [JsonPropertyName("rotacao_corrigida")]
    public int RotacaoCorrigida { get; set; }
}

public sealed class CartaDto
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("nome")]
    public string Nome { get; set; } = "";

    [JsonPropertyName("tipo")]
    public string Tipo { get; set; } = "";

    [JsonPropertyName("naipe")]
    public string Naipe { get; set; } = "";

    [JsonPropertyName("cor")]
    public string Cor { get; set; } = "";

    [JsonPropertyName("simbolo")]
    public string Simbolo { get; set; } = "";

    [JsonPropertyName("numero")]
    public int? Numero { get; set; }

    [JsonPropertyName("pasta")]
    public string Pasta { get; set; } = "";

    [JsonPropertyName("arquivo")]
    public string Arquivo { get; set; } = "";

    [JsonPropertyName("origem")]
    public OrigemDto? Origem { get; set; }

    [JsonPropertyName("dimensoes")]
    public DimensoesDto? Dimensoes { get; set; }

    public int ValorBaseBlackjack() => Tipo switch
    {
        "as" => 11,
        "figura" => 10,
        "numerica" => Numero ?? 0,
        _ => 0
    };

    public bool IsJogavel => Tipo is "as" or "numerica" or "figura";
}
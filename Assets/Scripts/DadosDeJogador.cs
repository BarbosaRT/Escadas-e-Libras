using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Cores disponíveis para identificar os jogadores (GDD 2.1).</summary>
public enum CorJogador
{
    Verde,
    Amarelo,
    Azul,
    Vermelho,
    Roxo,
    Grafite
}

public static class CorJogadorExtensions
{
    /// <summary>Cor real usada na peça, no cartão do jogador e no gradiente da borda da tela.</summary>
    public static Color ToColor(this CorJogador cor)
    {
        switch (cor)
        {
            case CorJogador.Verde: return new Color32(46, 208, 86, 255);
            case CorJogador.Amarelo: return new Color32(255, 205, 74, 255);
            case CorJogador.Azul: return new Color32(74, 217, 255, 255);
            case CorJogador.Vermelho: return new Color32(197, 70, 66, 255);
            case CorJogador.Roxo: return new Color32(219, 100, 233, 255);
            case CorJogador.Grafite: return new Color32(73, 68, 84, 255);
            default: return Color.white;
        }
    }
}

/// <summary>Nome + cor escolhidos na Tela de Seleção de Jogadores.</summary>
[Serializable]
public struct ConfigJogador
{
    public string nome;
    public CorJogador cor;
    public Aparencia aparencia;

    public ConfigJogador(string nome, CorJogador cor, Aparencia aparencia = default)
    {
        this.nome = nome;
        this.cor = cor;
        this.aparencia = aparencia;
    }
}

/// <summary>Estado de um jogador durante a partida.</summary>
[Serializable]
public class Jogador
{
    public string nome;
    public CorJogador cor;
    public Aparencia aparencia;

    /// <summary>Casa atual no tabuleiro (0 = ainda não saiu do início).</summary>
    public int casaAtual;

    /// <summary>Último número sorteado na roleta (-1 = ainda não sorteou).</summary>
    public int ultimoNumero = -1;

    /// <summary>Peça que representa este jogador no tabuleiro (preenchida pela própria PecaJogador).</summary>
    [NonSerialized] public PecaJogador peca;

    public Color UnityColor => cor.ToColor();

    public Jogador(string nome, CorJogador cor, Aparencia aparencia = default)
    {
        this.nome = string.IsNullOrWhiteSpace(nome) ? "Jogador" : nome.Trim();
        this.cor = cor;
        this.aparencia = aparencia;
    }

    public void Resetar()
    {
        casaAtual = 0;
        ultimoNumero = -1;
    }
}

/// <summary>
/// Guarda nomes, cores e aparências entre cenas. A Tela de Seleção de Jogadores chama Definir(...)
/// e o GameManager lê aqui ao iniciar. Na tela de vitória, "jogar de novo" reaproveita
/// os mesmos dados (GDD 5.8) e "trocar jogadores" chama Limpar().
/// </summary>
public static class ConfiguracaoPartida
{
    public const int QuantidadeJogadores = 2;

    private static readonly List<ConfigJogador> jogadores = new List<ConfigJogador>();

    public static IReadOnlyList<ConfigJogador> Jogadores => jogadores;

    /// <summary>Verdadeiro se há 2 jogadores definidos e com cores diferentes.</summary>
    public static bool Valida =>
        jogadores.Count == QuantidadeJogadores && jogadores[0].cor != jogadores[1].cor;

    public static void Definir(ConfigJogador jogador1, ConfigJogador jogador2)
    {
        jogadores.Clear();
        jogadores.Add(jogador1);
        jogadores.Add(jogador2);
    }

    public static void Limpar() => jogadores.Clear();

    // Evita "lixo" de uma sessão anterior caso o Domain Reload esteja desativado no Editor.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetarAoIniciar() => jogadores.Clear();
}
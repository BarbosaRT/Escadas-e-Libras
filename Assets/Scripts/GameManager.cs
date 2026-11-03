using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public enum EstadoPartida
{
    Preparando,        // montando o turno (cores, outline, roleta fora da tela)
    RoletaEntrando,    // roleta deslizando pelo canto esquerdo
    AguardandoGiro,    // jogador da vez pode girar a roleta
    AguardandoJogada,  // número sorteado; jogador seleciona casas e confirma (a implementar)
    TrocandoTurno,     // roleta saindo e passando a vez
    FimDeJogo
}

/// <summary>
/// Gerencia o fluxo da partida de Escadas &amp; Libras (primeira parte):
///
/// 1. Mostra de quem é a vez (gradiente na borda da tela e outline na peça).
/// 2. A roleta entra deslizando pela esquerda, com a ordem dos números sorteada.
/// 3. O jogador gira a roleta e o número sorteado é registrado.
/// 4. O jogador faz sua jogada no tabuleiro (A IMPLEMENTAR) e a vez passa para o outro.
///
/// Pontos de integração para o tabuleiro:
///   - Evento OnNumeroSorteado(jogador, numero): libera a seleção de casas.
///   - Método FinalizarJogada(): chame quando a jogada terminou (peça já se moveu).
///   - Método DeclararVencedor(jogador): chame quando alguém alcançar a casa final.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Jogadores padrão (só usados se a Tela de Seleção não definir nada)")]
    [SerializeField]
    private List<ConfigJogador> jogadoresPadrao = new List<ConfigJogador>
    {
        new ConfigJogador("Jogador 1", CorJogador.Verde),
        new ConfigJogador("Jogador 2", CorJogador.Azul)
    };

    [Header("Representação dos jogadores (índice 0 = Jogador 1, índice 1 = Jogador 2)")]
    [SerializeField] private PecaJogador[] pecas = new PecaJogador[2];
    [SerializeField] private BordaTurnoUI bordaTurno;

    [Header("Roleta")]
    [SerializeField] private RoletaLibras roleta;
    [SerializeField] private PainelDeslizante painelRoleta;
    [Tooltip("Sorteia uma nova ordem dos números a cada turno. Desligado: só no início da partida.")]
    [SerializeField] private bool embaralharACadaTurno = true;
    [Tooltip("Esconde a roleta logo após o sorteio. Desligado: ela fica na tela até o fim da jogada.")]
    [SerializeField] private bool esconderRoletaAposSorteio = false;
    [SerializeField] private float atrasoAntesDeEsconder = 1.5f;

    [Header("Fluxo")]
    [SerializeField] private float pausaEntreTurnos = 0.4f;
    [Tooltip("PROVISÓRIO: botão que simula a jogada concluída. Remova quando o tabuleiro estiver pronto.")]
    [SerializeField] private Button botaoFinalizarProvisorio;

    // ---------- Eventos para o resto do jogo ----------
    public event Action<Jogador> OnTurnoIniciado;
    public event Action<Jogador, int> OnNumeroSorteado;
    public event Action<Jogador> OnJogadaFinalizada;
    public event Action<Jogador> OnVitoria;

    // ---------- Estado ----------
    public EstadoPartida Estado { get; private set; } = EstadoPartida.Preparando;
    public IReadOnlyList<Jogador> Jogadores => jogadores;
    public Jogador JogadorAtual => jogadores.Count > 0 ? jogadores[indiceAtual] : null;
    public int IndiceJogadorAtual => indiceAtual;

    /// <summary>Número sorteado no turno atual (-1 se ainda não girou).</summary>
    public int NumeroSorteado { get; private set; } = -1;

    private readonly List<Jogador> jogadores = new List<Jogador>();
    private int indiceAtual;
    private bool roletaJaEmbaralhada;
    private Coroutine rotinaEsconderRoleta;

    // ---------- Ciclo de vida ----------
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[GameManager] Já existe outro GameManager na cena.");
            Destroy(this);
            return;
        }
        Instance = this;
    }

    private void OnEnable()
    {
        if (Instance != this) return;

        if (roleta != null) roleta.aoParar.AddListener(OnRoletaParou);
        if (botaoFinalizarProvisorio != null) botaoFinalizarProvisorio.onClick.AddListener(FinalizarJogada);
    }

    private void OnDisable()
    {
        if (roleta != null) roleta.aoParar.RemoveListener(OnRoletaParou);
        if (botaoFinalizarProvisorio != null) botaoFinalizarProvisorio.onClick.RemoveListener(FinalizarJogada);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        if (Instance != this) return;

        if (roleta == null || painelRoleta == null)
        {
            Debug.LogError("[GameManager] Arraste a Roleta e o Painel Deslizante da roleta no Inspector.");
            enabled = false;
            return;
        }

        CriarJogadores();
        if (jogadores.Count == 0) return;

        ReiniciarPartida();
    }

    // ---------- API pública ----------

    /// <summary>
    /// Começa (ou recomeça) a partida com os MESMOS nomes e cores (GDD 5.8: "jogar de novo").
    /// O Jogador 1 sempre começa.
    /// </summary>
    public void ReiniciarPartida()
    {
        StopAllCoroutines();
        rotinaEsconderRoleta = null;

        foreach (var jogador in jogadores) jogador.Resetar();
        indiceAtual = 0;
        roletaJaEmbaralhada = false;

        roleta.Interagivel = false;
        painelRoleta.EsconderImediato();
        if (botaoFinalizarProvisorio != null) botaoFinalizarProvisorio.gameObject.SetActive(false);

        StartCoroutine(RotinaIniciarTurno());
    }

    /// <summary>
    /// Chame quando a jogada do jogador atual terminou (peça já se moveu e escadas/trampolins
    /// foram resolvidos). Passa a vez para o próximo jogador.
    /// </summary>
    public void FinalizarJogada()
    {
        if (Estado != EstadoPartida.AguardandoJogada) return;

        Estado = EstadoPartida.TrocandoTurno;

        if (rotinaEsconderRoleta != null)
        {
            StopCoroutine(rotinaEsconderRoleta);
            rotinaEsconderRoleta = null;
        }
        if (botaoFinalizarProvisorio != null) botaoFinalizarProvisorio.gameObject.SetActive(false);

        OnJogadaFinalizada?.Invoke(JogadorAtual);

        // Quem escutou o evento pode ter declarado vitória: nesse caso, não troca o turno.
        if (Estado == EstadoPartida.FimDeJogo) return;

        StartCoroutine(RotinaTrocarTurno());
    }

    /// <summary>Encerra a partida com um vencedor (a tela de vitória será ligada ao evento OnVitoria).</summary>
    public void DeclararVencedor(Jogador vencedor)
    {
        if (Estado == EstadoPartida.FimDeJogo) return;

        StopAllCoroutines();
        rotinaEsconderRoleta = null;
        Estado = EstadoPartida.FimDeJogo;

        roleta.Interagivel = false;
        if (botaoFinalizarProvisorio != null) botaoFinalizarProvisorio.gameObject.SetActive(false);
        StartCoroutine(painelRoleta.Esconder());

        OnVitoria?.Invoke(vencedor);
    }

    // ---------- Montagem dos jogadores ----------
    private void CriarJogadores()
    {
        IReadOnlyList<ConfigJogador> configs;

        if (ConfiguracaoPartida.Valida)
        {
            configs = ConfiguracaoPartida.Jogadores;
        }
        else
        {
            if (ConfiguracaoPartida.Jogadores.Count > 0)
                Debug.LogWarning("[GameManager] Configuração da partida inválida; usando os jogadores padrão.");
            configs = jogadoresPadrao;
        }

        jogadores.Clear();
        for (int i = 0; i < configs.Count; i++)
        {
            var jogador = new Jogador(configs[i].nome, configs[i].cor);
            jogadores.Add(jogador);

            if (pecas != null && i < pecas.Length && pecas[i] != null) pecas[i].Configurar(jogador);
        }

        if (jogadores.Count != ConfiguracaoPartida.QuantidadeJogadores)
        {
            Debug.LogError("[GameManager] A partida precisa de exatamente 2 jogadores.");
            jogadores.Clear();
        }
        else if (jogadores[0].cor == jogadores[1].cor)
        {
            Debug.LogWarning("[GameManager] Os dois jogadores estão com a mesma cor.");
        }
    }

    // ---------- Turnos ----------
    private IEnumerator RotinaIniciarTurno()
    {
        Estado = EstadoPartida.Preparando;
        NumeroSorteado = -1;
        Jogador jogador = JogadorAtual;

        AtualizarIndicadoresDeTurno();
        OnTurnoIniciado?.Invoke(jogador);

        // A roleta ainda está fora da tela: momento certo para sortear a nova ordem dos números.
        if (embaralharACadaTurno || !roletaJaEmbaralhada)
        {
            roleta.StartRound();
            roletaJaEmbaralhada = true;
        }
        roleta.Interagivel = false; // só libera quando terminar de deslizar

        Estado = EstadoPartida.RoletaEntrando;
        yield return painelRoleta.Mostrar();

        roleta.Interagivel = true;
        Estado = EstadoPartida.AguardandoGiro;
    }

    private IEnumerator RotinaTrocarTurno()
    {
        yield return painelRoleta.Esconder(); // sem efeito se já estiver escondida

        if (pausaEntreTurnos > 0f) yield return new WaitForSecondsRealtime(pausaEntreTurnos);

        indiceAtual = (indiceAtual + 1) % jogadores.Count;
        yield return RotinaIniciarTurno();
    }

    /// <summary>Chamado pela roleta quando ela para completamente em um número.</summary>
    private void OnRoletaParou(int numero)
    {
        if (Estado != EstadoPartida.AguardandoGiro) return;

        roleta.Interagivel = false; // o sorteio vale uma vez por turno

        NumeroSorteado = numero;
        JogadorAtual.ultimoNumero = numero;
        Estado = EstadoPartida.AguardandoJogada;

        if (botaoFinalizarProvisorio != null) botaoFinalizarProvisorio.gameObject.SetActive(true);

        OnNumeroSorteado?.Invoke(JogadorAtual, numero);

        if (esconderRoletaAposSorteio)
            rotinaEsconderRoleta = StartCoroutine(RotinaEsconderRoletaAposSorteio());
    }

    private IEnumerator RotinaEsconderRoletaAposSorteio()
    {
        yield return new WaitForSecondsRealtime(atrasoAntesDeEsconder);

        if (Estado != EstadoPartida.AguardandoJogada) yield break;
        yield return painelRoleta.Esconder();

        rotinaEsconderRoleta = null;
    }

    // ---------- Representação visual do turno ----------
    private void AtualizarIndicadoresDeTurno()
    {
        if (bordaTurno != null) bordaTurno.DefinirCor(JogadorAtual.UnityColor);

        for (int i = 0; i < jogadores.Count; i++)
        {
            bool ativo = i == indiceAtual;

            if (pecas != null && i < pecas.Length && pecas[i] != null) pecas[i].DefinirDestaque(ativo);
        }
    }
}
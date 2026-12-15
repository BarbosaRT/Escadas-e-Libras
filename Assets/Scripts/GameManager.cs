using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

public enum EstadoPartida
{
    Preparando,        // montando o turno (cores, outline, roleta fora da tela)
    RoletaEntrando,    // roleta deslizando pelo canto esquerdo
    AguardandoGiro,    // jogador da vez pode girar a roleta
    AguardandoJogada,  // número sorteado; jogador seleciona as casas e confirma
    MovendoPeca,       // peça caminhando pelas casas selecionadas
    TrocandoTurno,     // roleta saindo e passando a vez
    FimDeJogo
}

/// <summary>
/// Gerencia o fluxo da partida de Escadas &amp; Libras:
///
/// 1. Mostra de quem é a vez (gradiente na borda da tela e outline na peça).
/// 2. A roleta entra deslizando pela esquerda, com a ordem dos números sorteada.
/// 3. O jogador gira a roleta e o número sorteado é registrado.
/// 4. O jogador seleciona as casas no tabuleiro e aperta Confirmar.
/// 5. A peça caminha pelas casas selecionadas e a vez passa para o outro jogador.
///
/// Pontos de integração para o que ainda falta (acerto/erro, escadas, trampolins):
///   - OnJogadaConfirmada(jogador, casasSelecionadas, acertou): momento do feedback de acerto/erro.
///   - Tabuleiro.PecaChegouNaCasa: a peça pousou em uma casa (para escadas, trampolins, sons).
///   - FinalizarJogada(): passa a vez (já é chamado ao fim do movimento).
///   - DeclararVencedor(jogador): já é chamado quando a peça chega à casa final.
/// </summary>
public partial class GameManager : MonoBehaviour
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

    [Header("Tabuleiro")]
    [Tooltip("Sem tabuleiro, o botão Confirmar apenas passa a vez (modo provisório).")]
    [SerializeField] private Tabuleiro tabuleiro;
    [Tooltip("Botão de confirmar a jogada. Fica visível só enquanto o jogador escolhe as casas.")]
    [SerializeField, FormerlySerializedAs("botaoFinalizarProvisorio")] private Button botaoConfirmar;

    [Header("Roleta")]
    [SerializeField] private RoletaLibras roleta;
    [SerializeField] private PainelDeslizante painelRoleta;
    [Tooltip("Sorteia uma nova ordem dos números a cada turno. Desligado: só no início da partida.")]
    [SerializeField] private bool embaralharACadaTurno = true;
    [Tooltip("Tempo que a roleta fica na tela depois do sorteio (para o jogador ver o sinal) antes de sair do caminho.")]
    [SerializeField] private float atrasoAntesDeEsconder = 1.5f;

    [Header("Fluxo")]
    [SerializeField] private float pausaEntreTurnos = 0.4f;
    [Header("Trampolins fixos")]
    [Tooltip("Quantos trampolins são distribuídos (casas aleatórias, recuo de 1 a 5) no início de cada partida.")]
    [SerializeField, Min(0)] private int quantidadeDeTrampolins = 4;

    [Header("Eventos especiais")]
    [Tooltip("Chance de surgir uma escada quando o jogador acerta a casa.")]
    [SerializeField, Range(0f, 1f)] private float chanceDeEscada = 0.1f;
    // ---------- Eventos para o resto do jogo ----------
    public event Action<Jogador> OnTurnoIniciado;
    public event Action<Jogador, int> OnNumeroSorteado;

    /// <summary>Jogador confirmou: (jogador, casas selecionadas, acertou a quantidade do número sorteado).</summary>
    public event Action<Jogador, int, bool> OnJogadaConfirmada;

    public event Action<Jogador> OnJogadaFinalizada;
    public event Action<Jogador> OnVitoria;

    // ---------- Estado ----------
    public EstadoPartida Estado { get; private set; } = EstadoPartida.Preparando;
    public IReadOnlyList<Jogador> Jogadores => jogadores;
    public Jogador JogadorAtual => jogadores.Count > 0 ? jogadores[indiceAtual] : null;
    public int IndiceJogadorAtual => indiceAtual;

    /// <summary>Número sorteado no turno atual (-1 se ainda não girou).</summary>
    public int NumeroSorteado { get; private set; } = -1;

    /// <summary>
    /// Quantas casas o jogador deveria selecionar. Não é preciso tirar o valor exato para chegar
    /// ao fim: se faltam menos casas que o número sorteado, o certo é selecionar até a casa final.
    /// </summary>
    public int QuantidadeEsperada
    {
        get
        {
            if (tabuleiro == null || NumeroSorteado < 0 || JogadorAtual == null) return 0;
            return Mathf.Min(NumeroSorteado, tabuleiro.CasaFinal - JogadorAtual.casaAtual);
        }
    }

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
        if (botaoConfirmar != null) botaoConfirmar.onClick.AddListener(ConfirmarJogada);
        if (tabuleiro != null) tabuleiro.QuantidadeSelecionadaMudou += AoQuantidadeSelecionadaMudar;
    }

    private void OnDisable()
    {
        SalvarMusica();
        if (roleta != null) roleta.aoParar.RemoveListener(OnRoletaParou);
        if (botaoConfirmar != null) botaoConfirmar.onClick.RemoveListener(ConfirmarJogada);
        if (tabuleiro != null) tabuleiro.QuantidadeSelecionadaMudou -= AoQuantidadeSelecionadaMudar;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    [Header("Som da vitória")]
    [SerializeField] private AudioSource musicaPartida;
    [SerializeField] private AudioClip musicaVitoria, efeitoVitoria;
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup grupoEfeito;
    private AudioSource fonteEfeito;
    [SerializeField] private AudioClip segundaMusica;
    [SerializeField, Min(0.05f)] private float duracaoFade = 0.85f;
    private AudioClip temaPartida;
    private AudioSource fonteVitoria;
    private float volumeMusica;
    private float progressoFade;
    private float progressoEntradaFaixa;
    private float volumePartidaNaVitoria;
    private float volumeInicialVitoria;
    private float volumeVitoriaNaRevanche;
    private bool emVitoria;
    private const string ChaveFaixa = "Partida.Faixa";
    private const string ChavePosicao = "Partida.Amostra";
    private bool semFoco, suspenso;
    private int amostraAtual;
    private AudioClip faixaAtual;

    private void SalvarMusica()
    {
        // A fonte pode já ter sido destruída ao descarregar a cena.
        if (encerrandoTutorial || emVitoria || faixaAtual == null) return;
        PlayerPrefs.SetString(ChaveFaixa, faixaAtual.name);
        PlayerPrefs.SetInt(ChavePosicao, amostraAtual);
        PlayerPrefs.Save();
    }

    private void OnApplicationFocus(bool foco)
    {
        semFoco = !foco;
        AtualizarPausaMusica();
    }

    private void OnApplicationPause(bool pausa)
    {
        suspenso = pausa;
        AtualizarPausaMusica();
    }

    private void AtualizarPausaMusica()
    {
        if (fonteVitoria == null) return;
        if (semFoco || suspenso)
        {
            if (!emVitoria && musicaPartida.isPlaying)
                amostraAtual = musicaPartida.timeSamples;
            musicaPartida.Pause();
            fonteVitoria.Pause();
            SalvarMusica();
            return;
        }
        musicaPartida.UnPause();
        fonteVitoria.UnPause();
        if (!encerrandoTutorial && !emVitoria && !musicaPartida.isPlaying && faixaAtual != null)
            TocarFaixa(faixaAtual, amostraAtual);
    }

    private void TocarFaixa(AudioClip faixa, int amostra = 0)
    {
        faixaAtual = faixa;
        amostraAtual = amostra >= 0 && amostra < faixa.samples ? amostra : 0;
        musicaPartida.Stop();
        musicaPartida.clip = faixa;
        musicaPartida.timeSamples = amostraAtual;
        progressoEntradaFaixa = 0f;
        musicaPartida.volume = 0f;
        musicaPartida.Play();
        if (semFoco || suspenso) musicaPartida.Pause();
    }

    private void IniciarMusica()
    {
        string nome = PlayerPrefs.GetString(ChaveFaixa);
        AudioClip salva = nome == temaPartida.name ? temaPartida :
            segundaMusica != null && nome == segundaMusica.name ? segundaMusica : null;
        if (salva != null) TocarFaixa(salva, PlayerPrefs.GetInt(ChavePosicao));
        else TocarFaixa(segundaMusica != null && UnityEngine.Random.Range(0, 2) == 1 ? segundaMusica : temaPartida);
    }

    private void AnteciparVitoria()
    {
        if (emVitoria) return;
        emVitoria = true;
        PlayerPrefs.DeleteKey(ChaveFaixa);
        PlayerPrefs.DeleteKey(ChavePosicao);
        PlayerPrefs.Save();
        progressoFade = 0f;
        volumePartidaNaVitoria = musicaPartida.volume;
        volumeInicialVitoria = fonteVitoria.isPlaying ? fonteVitoria.volume : 0f;
        fonteVitoria.volume = volumeInicialVitoria;
        if (!fonteVitoria.isPlaying) fonteVitoria.Play();
        if (semFoco || suspenso) fonteVitoria.Pause();
    }

    private void RetomarMusicaDePartida()
    {
        emVitoria = false;
        volumeVitoriaNaRevanche = fonteVitoria.volume;
        fonteEfeito.Stop();
        IniciarMusica();
    }

    // A troca de estado em DeclararVencedor interrompe as corrotinas de jogada.
    // O fade continua até o fim, mesmo quando falta só uma casa.
    private void Update()
    {
        if (encerrandoTutorial || fonteVitoria == null || AudioListener.pause || semFoco || suspenso) return;
        if (emVitoria)
        {
            if (progressoFade >= 1f) return;
            progressoFade = Mathf.MoveTowards(progressoFade, 1f, Time.unscaledDeltaTime / duracaoFade);
            float angulo = progressoFade * Mathf.PI * 0.5f;
            musicaPartida.volume = volumePartidaNaVitoria * Mathf.Max(0f, Mathf.Cos(angulo));
            fonteVitoria.volume = Mathf.Lerp(volumeInicialVitoria, volumeMusica, Mathf.Sin(angulo));
            if (progressoFade >= 1f) musicaPartida.Stop();
        }
        else if (!musicaPartida.isPlaying && musicaPartida.isActiveAndEnabled)
        {
            TocarFaixa(musicaPartida.clip == temaPartida && segundaMusica != null
                ? segundaMusica : temaPartida);
        }
        else if (musicaPartida.isPlaying)
        {
            amostraAtual = musicaPartida.timeSamples;
            float segundosRestantes = (faixaAtual.samples - amostraAtual) /
                (faixaAtual.frequency * Mathf.Max(0.01f, musicaPartida.pitch));
            progressoEntradaFaixa = Mathf.MoveTowards(progressoEntradaFaixa, 1f,
                Time.unscaledDeltaTime / duracaoFade);
            float angulo = progressoEntradaFaixa * Mathf.PI * 0.5f;
            float saidaFaixa = Mathf.SmoothStep(0f, 1f, segundosRestantes / duracaoFade);
            musicaPartida.volume = volumeMusica * Mathf.Sin(angulo) * saidaFaixa;

            if (fonteVitoria.isPlaying)
            {
                fonteVitoria.volume = volumeVitoriaNaRevanche * Mathf.Max(0f, Mathf.Cos(angulo));
                if (progressoEntradaFaixa >= 1f) fonteVitoria.Stop();
            }
        }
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

        temaPartida = musicaPartida.clip;
        volumeMusica = musicaPartida.volume;
        musicaPartida.loop = false;
        segundaMusica?.LoadAudioData();
        musicaVitoria.LoadAudioData();
        efeitoVitoria.LoadAudioData();
        fonteVitoria = gameObject.AddComponent<AudioSource>();
        fonteVitoria.playOnAwake = false;
        fonteVitoria.outputAudioMixerGroup = musicaPartida.outputAudioMixerGroup;
        fonteVitoria.loop = true;
        fonteVitoria.clip = musicaVitoria;
        fonteEfeito = gameObject.AddComponent<AudioSource>();
        fonteEfeito.playOnAwake = false;
        fonteEfeito.outputAudioMixerGroup = grupoEfeito;
        fonteEfeito.clip = efeitoVitoria;
        IniciarMusica();

        CriarJogadores();
        if (jogadores.Count == 0) return;

        PrepararTutorial();
        ReiniciarPartida();
    }

    // ---------- API pública ----------

    /// <summary>
    /// Começa (ou recomeça) a partida com os MESMOS nomes e cores (GDD 5.8: "jogar de novo").
    /// O Jogador 1 sempre começa e as peças voltam ao ponto de partida.
    /// </summary>
    public void ReiniciarPartida()
    {
        StopAllCoroutines();
        rotinaEsconderRoleta = null;

        if (emVitoria) RetomarMusicaDePartida();

        foreach (var jogador in jogadores) jogador.Resetar();
        indiceAtual = 0;
        roletaJaEmbaralhada = false;

        if (tabuleiro != null)
        {
            tabuleiro.ResetarPartida(jogadores);
            tabuleiro.SortearTrampolins(TutorialAtivo ? 0 : quantidadeDeTrampolins);
        }

        roleta.Interagivel = false;
        painelRoleta.EsconderImediato();
        if (botaoConfirmar != null) botaoConfirmar.gameObject.SetActive(false);

        StartCoroutine(RotinaIniciarTurno());
    }

    /// <summary>
    /// Chamado pelo botão Confirmar. Se a seleção é válida, a peça caminha pelas casas escolhidas.
    /// </summary>
    public void ConfirmarJogada()
    {
        if (Estado != EstadoPartida.AguardandoJogada) return;

        // Sem tabuleiro ligado: comportamento provisório, só passa a vez.
        if (tabuleiro == null)
        {
            FinalizarJogada();
            return;
        }

        if (!PodeConfirmar()) return;

        CancelarEsconderRoleta();
        if (botaoConfirmar != null) botaoConfirmar.gameObject.SetActive(false);

        StartCoroutine(RotinaExecutarJogada());
    }

    /// <summary>
    /// Passa a vez para o próximo jogador (peça já se moveu e os efeitos foram resolvidos).
    /// </summary>
    public void FinalizarJogada()
    {
        if (Estado != EstadoPartida.AguardandoJogada && Estado != EstadoPartida.MovendoPeca) return;

        Estado = EstadoPartida.TrocandoTurno;

        CancelarEsconderRoleta();
        if (botaoConfirmar != null) botaoConfirmar.gameObject.SetActive(false);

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
        if (tabuleiro != null) tabuleiro.CancelarSelecao();
        if (botaoConfirmar != null) botaoConfirmar.gameObject.SetActive(false);
        StartCoroutine(painelRoleta.Esconder());

        AnteciparVitoria();
        fonteEfeito.Play();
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
            var jogador = new Jogador(configs[i].nome, configs[i].cor, configs[i].aparencia);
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

        if (tabuleiro != null) tabuleiro.CancelarSelecao();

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

        if (TutorialAtivo)
        {
            OnNumeroSorteado?.Invoke(JogadorAtual, numero);
            StartCoroutine(MostrarSinalTutorial());
            return;
        }

        // Libera a seleção de casas, com os tiles acendendo na cor do jogador.
        if (tabuleiro != null) tabuleiro.IniciarSelecao(JogadorAtual);

        if (botaoConfirmar != null)
        {
            botaoConfirmar.gameObject.SetActive(true);
            botaoConfirmar.interactable = PodeConfirmar();
        }

        OnNumeroSorteado?.Invoke(JogadorAtual, numero);

        rotinaEsconderRoleta = StartCoroutine(RotinaEsconderRoletaAposSorteio());
    }

    private IEnumerator RotinaEsconderRoletaAposSorteio()
    {
        yield return new WaitForSecondsRealtime(atrasoAntesDeEsconder);

        if (Estado != EstadoPartida.AguardandoJogada) yield break;
        yield return painelRoleta.Esconder();

        rotinaEsconderRoleta = null;
    }

    // ---------- Jogada ----------
    private IEnumerator RotinaExecutarJogada()
    {
        Estado = EstadoPartida.MovendoPeca;
        Jogador jogador = JogadorAtual;

        int casaDeOrigem = jogador.casaAtual;
        int selecionadas = tabuleiro.QuantidadeSelecionada;
        bool acertou = selecionadas == QuantidadeEsperada;

        // Casa em que a peça deveria ter parado. Precisa ser calculada ANTES do movimento,
        // porque QuantidadeEsperada depende da casa atual do jogador.
        int casaCerta = casaDeOrigem + QuantidadeEsperada;

        // Aqui entrarão o feedback de acerto/erro (partículas, trampolim de erro, vibração).
        OnJogadaConfirmada?.Invoke(jogador, selecionadas, acertou);

        // Libera a visão do tabuleiro enquanto a peça anda.
        StartCoroutine(painelRoleta.Esconder());

        bool chegadaFinal = acertou && casaCerta == tabuleiro.CasaFinal;
        if (chegadaFinal) AnteciparVitoria();
        yield return tabuleiro.ExecutarMovimento(jogador, chegadaFinal);

        // Errou a quantidade: a mola surge sob a peça e a lança para trás (GDD 2.7.2).
        if (!acertou)
        {
            yield return tabuleiro.ExecutarErro(jogador, casaDeOrigem, casaCerta);
        }
        // Acertou: 10% de chance de surgir uma escada (GDD 2.2.1), a não ser que já tenha chegado ao fim.
        else if (!TutorialAtivo && jogador.casaAtual < tabuleiro.CasaFinal && UnityEngine.Random.value < chanceDeEscada)
        {
            yield return tabuleiro.ExecutarEscada(jogador, AnteciparVitoria);
        }

        // Onde quer que a peça tenha parado (movimento, escada ou lançamento do erro), se a casa tem
        // trampolim ela é lançada para trás; se cair em outro trampolim, é lançada de novo.
        yield return tabuleiro.ExecutarTrampolim(jogador);
        if (TutorialAtivo)
        {
            yield return EncerrarLicaoTutorial();
            yield break;
        }

        if (jogador.casaAtual >= tabuleiro.CasaFinal)
        {
            DeclararVencedor(jogador);
            yield break;
        }

        FinalizarJogada();
    }

    /// <summary>Confirmar só é possível com pelo menos 1 casa selecionada (ou se o número sorteado foi 0).</summary>
    private bool PodeConfirmar()
    {
        if (tabuleiro == null) return true;
        if (TutorialAtivo) return tabuleiro.SelecaoAtiva && tabuleiro.QuantidadeSelecionada == DestinoTutorial;
        return tabuleiro.QuantidadeSelecionada > 0 || QuantidadeEsperada == 0;
    }

    private void AoQuantidadeSelecionadaMudar(int quantidade)
    {
        if (botaoConfirmar != null && Estado == EstadoPartida.AguardandoJogada)
            botaoConfirmar.interactable = PodeConfirmar();
    }

    private void CancelarEsconderRoleta()
    {
        if (rotinaEsconderRoleta == null) return;

        StopCoroutine(rotinaEsconderRoleta);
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

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Gerencia as casas do tabuleiro e a seleção do percurso (GDD 2.1):
///
/// - As casas funcionam como toggles e a seleção sempre é um trecho contínuo a partir da peça.
///   Tocar na casa 8 seleciona de 1 a 8; com 1-8 selecionadas, tocar na 6 deixa só de 1 a 5.
/// - Ao confirmar, a peça caminha pelas casas selecionadas, uma a uma.
///
/// Toque/clique: o próprio Tabuleiro lê o ponteiro (mouse ou dedo) e descobre qual tile foi tocado.
/// Só botões e a roleta bloqueiam o toque; imagens decorativas do Canvas (fundos, painéis,
/// bordas) NÃO bloqueiam, mesmo com "Raycast Target" ligado.
///
/// Numeração: a lista "casas" começa na Casa 1. A posição 0 do jogador (casaAtual = 0) é o ponto
/// de partida, ou seja, onde a peça foi colocada na cena. A última casa da lista é a casa final.
/// </summary>
public class Tabuleiro : MonoBehaviour
{
    [Header("Casas, na ordem do percurso (Casa 1 ... Casa 24, Casa Final)")]
    [SerializeField] private List<TileTabuleiro> casas = new List<TileTabuleiro>();

    [Header("Seleção")]
    [Tooltip("Atraso entre cada casa acendendo quando várias são selecionadas de uma vez (efeito de onda).")]
    [SerializeField] private float atrasoOndaSelecao = 0.04f;
    [Tooltip("Se o dedo/mouse andar mais que isso (em pixels) entre apertar e soltar, não conta como toque.")]
    [SerializeField] private float limiarArrastoPx = 15f;

    [Header("Dois jogadores na mesma casa")]
    [Tooltip("Distância entre as peças quando dividem a mesma casa, em unidades do mundo.")]
    [SerializeField] private float separacaoNaCasa = 0.35f;
    [Tooltip("Direção em que as peças se afastam uma da outra. Em jogo 2D costuma ser a horizontal (1, 0, 0).")]
    [SerializeField] private Vector3 eixoSeparacao = Vector3.right;

    [Header("Trampolim de erro")]
    [Tooltip("Prefab da mola (com o script MolaErro). Surge sob a peça quando o jogador erra a quantidade de casas.")]
    [SerializeField] private MolaErro prefabMola;
    [Tooltip("Ajuste da posição da mola em relação aos pés da peça.")]
    [SerializeField] private Vector3 deslocamentoDaMola = Vector3.zero;
    [Tooltip("Desenha a mola logo abaixo da peça (ordem de desenho), para a peça ficar por cima dela.")]
    [SerializeField] private bool desenharMolaAbaixoDaPeca = true;

    [Header("Câmera")]
    [Tooltip("Câmera que enxerga o tabuleiro. Vazio = Camera.main.")]
    [SerializeField] private Camera cameraDoTabuleiro;
    [Header("Escada (evento especial)")]
    [Tooltip("Prefab da escada (com o script EscadaEvento).")]
    [SerializeField] private EscadaEvento prefabEscada;
    [Tooltip("Pausa depois da escada ficar pronta, antes da peça começar a subir.")]
    [SerializeField] private float pausaAposConstruirEscada = 0.35f;

    [Header("Sons")]
    [Tooltip("Grupo do Audio Mixer por onde os sons do tabuleiro saem (ex.: SFX). Vazio = saída padrão, sem mixer.")]
    [SerializeField] private AudioMixerGroup grupoMixer;
    [Tooltip("Toca quando a escada aparece.")]
    [SerializeField] private AudioClip somEscada;
    [SerializeField, Range(0f, 1f)] private float volumeEscada = 0.9f;
    [Tooltip("Variação aleatória do pitch para cada lado (0 = sempre igual).")]
    [SerializeField, Range(0f, 0.3f)] private float variacaoPitchEscada = 0.05f;
    // ---------- Estado público ----------
    /// <summary>Número da casa final (24 casas + final = 25).</summary>
    public int CasaFinal => casas.Count;
    public bool SelecaoAtiva { get; private set; }
    public int QuantidadeSelecionada { get; private set; }

    /// <summary>Casa em que a peça está quando a seleção começou (0 = ponto de partida).</summary>
    public int CasaBase { get; private set; }

    /// <summary>Disparado sempre que a quantidade de casas selecionadas muda.</summary>
    public event Action<int> QuantidadeSelecionadaMudou;

    /// <summary>Disparado quando a peça pousa em cada casa durante o movimento (jogador, número da casa).</summary>
    public event Action<Jogador, int> PecaChegouNaCasa;

    /// <summary>
    /// Disparado no instante em que a mola lança a peça (jogador, casa para onde ela vai).
    /// Ponto de encaixe para o som "fuuuu", o som de erro e a vibração do aparelho.
    /// </summary>
    public event Action<Jogador, int> MolaAcionada;

    private readonly List<RaycastResult> resultadosUI = new List<RaycastResult>();
    private bool rastreandoToque;
    private IReadOnlyList<Jogador> jogadoresPartida;
    private Vector2 posicaoApertou;
    private AudioSource fonteSons;

    private void Awake()
    {
        fonteSons = gameObject.AddComponent<AudioSource>();
        fonteSons.playOnAwake = false;
        fonteSons.spatialBlend = 0f; // 2D
        fonteSons.outputAudioMixerGroup = grupoMixer;

        for (int i = 0; i < casas.Count; i++)
        {
            if (casas[i] == null)
            {
                Debug.LogError("[Tabuleiro] Há uma casa vazia na posição " + i + " da lista.", this);
                continue;
            }

            casas[i].Inicializar(this, i);

            if (casas[i].GetComponent<Collider2D>() == null && casas[i].GetComponent<Collider>() == null)
                Debug.LogWarning("[Tabuleiro] O tile '" + casas[i].name + "' não tem Collider2D/Collider e não poderá ser clicado.", casas[i]);
        }
    }

    private void Start()
    {
        if (ObterCamera() == null)
            Debug.LogWarning("[Tabuleiro] Nenhuma câmera encontrada: arraste a câmera no campo 'Camera Do Tabuleiro'.", this);
    }

    private void Update()
    {
        if (!SelecaoAtiva)
        {
            rastreandoToque = false;
            return;
        }

        if (!LerPonteiro(out Vector2 posicao, out bool apertou, out bool soltou)) return;

        if (apertou)
        {
            // Se começou sobre um botão ou sobre a roleta, não é um toque no tabuleiro.
            rastreandoToque = !PonteiroSobreUIInterativa(posicao);
            posicaoApertou = posicao;
        }
        else if (soltou && rastreandoToque)
        {
            rastreandoToque = false;

            // Arrastou (ex.: mover a câmera) em vez de tocar.
            if ((posicao - posicaoApertou).magnitude > limiarArrastoPx) return;

            TileTabuleiro tile = TileEm(posicao);
            if (tile != null) AoClicarTile(tile);
        }
    }

    // ---------- Seleção ----------

    /// <summary>Começa a seleção para o jogador da vez. Os tiles acendem na cor dele.</summary>
    public void IniciarSelecao(Jogador jogador)
    {
        LimparSelecao();

        CasaBase = jogador.casaAtual;
        foreach (var tile in casas)
        {
            if (tile != null) tile.DefinirCorDestaque(jogador.UnityColor);
        }

        rastreandoToque = false;
        SelecaoAtiva = true;
        QuantidadeSelecionadaMudou?.Invoke(0);
    }

    /// <summary>Cancela a seleção e apaga todos os highlights.</summary>
    public void CancelarSelecao()
    {
        SelecaoAtiva = false;
        LimparSelecao();
    }

    /// <summary>Aplica um toque em um tile (chamado pela detecção de toque; também pode ser usado em testes).</summary>
    public void AoClicarTile(TileTabuleiro tile)
    {
        if (!SelecaoAtiva) return;

        int numeroDaCasa = tile.Indice + 1;
        int distancia = numeroDaCasa - CasaBase;
        if (distancia <= 0) return; // casa atrás da peça (ou a que ela está)

        // Casa já selecionada: desativa ela e tudo que vem depois. Senão: seleciona até ela.
        // bool jaSelecionada = distancia <= QuantidadeSelecionada;
        // DefinirQuantidade(jaSelecionada ? distancia - 1 : distancia);
        DefinirQuantidade(distancia);
    }

    private void DefinirQuantidade(int nova)
    {
        int maximo = casas.Count - CasaBase;
        nova = Mathf.Clamp(nova, 0, maximo);
        if (nova == QuantidadeSelecionada) return;

        int antiga = QuantidadeSelecionada;
        QuantidadeSelecionada = nova;

        for (int i = 0; i < casas.Count; i++)
        {
            if (casas[i] == null) continue;

            bool estavaSelecionada = i >= CasaBase && i < CasaBase + antiga;
            bool ficaSelecionada = i >= CasaBase && i < CasaBase + nova;
            if (estavaSelecionada == ficaSelecionada) continue;

            // Casas novas acendem em onda, uma depois da outra.
            float atraso = ficaSelecionada ? (i - (CasaBase + antiga)) * atrasoOndaSelecao : 0f;
            casas[i].DefinirSelecionado(ficaSelecionada, atraso);
        }

        QuantidadeSelecionadaMudou?.Invoke(nova);
    }

    private void LimparSelecao()
    {
        QuantidadeSelecionada = 0;
        foreach (var tile in casas)
        {
            if (tile != null) tile.DefinirSelecionado(false);
        }
    }

    // ---------- Movimento ----------

    /// <summary>
    /// Faz a peça do jogador caminhar pelas casas selecionadas e atualiza jogador.casaAtual.
    /// Use com "yield return".
    /// </summary>
    public IEnumerator ExecutarMovimento(Jogador jogador)
    {
        SelecaoAtiva = false; // trava novos toques

        int origem = CasaBase;
        int quantidade = QuantidadeSelecionada;

        if (quantidade > 0 && jogador.peca != null)
        {
            // Em TODAS as casas do caminho a peça pousa na posição de repouso, que já leva em conta
            // quem está lá: sozinha fica no centro, acompanhada fica ao lado do outro jogador.
            var destinos = new List<Vector3>(quantidade);
            for (int i = 0; i < quantidade; i++)
            {
                int casa = origem + i + 1;
                destinos.Add(PosicaoDeRepouso(jogador, casa, null, jogador));
            }

            yield return jogador.peca.CaminharPor(destinos,
                aoChegar: passo =>
                {
                    // A peça acabou de pousar na casa (origem + passo + 1): o tile "apaga" atrás dela.
                    casas[origem + passo].DefinirSelecionado(false);
                    jogador.casaAtual = origem + passo + 1;
                    PecaChegouNaCasa?.Invoke(jogador, jogador.casaAtual);
                },
                aoIniciarPasso: passo =>
                {
                    int casaDeSaida = origem + passo;       // casa que a peça está deixando
                    int casaDeEntrada = origem + passo + 1; // casa para onde ela vai pular

                    // Quem ficou na casa que ela deixou volta para o centro.
                    ReposicionarOcupantes(casaDeSaida, jogador, null);

                    // Quem está na casa para onde ela vai abre espaço (vale para casas de passagem também).
                    ReposicionarOcupantes(casaDeEntrada, null, jogador);
                });
        }

        jogador.casaAtual = origem + quantidade;
        LimparSelecao();
    }

    /// <summary>
    /// Erro (GDD 2.7.2): uma mola surge sob a peça e a lança para trás, em cambalhota, fazendo-a
    /// recuar 1 ou 2 casas (50% cada) a partir da casa em que estava ANTES da jogada
    /// (nunca abaixo do ponto de partida). Use com "yield return", depois de ExecutarMovimento.
    /// </summary>
    public IEnumerator ExecutarErro(Jogador jogador, int casaDeOrigem)
    {
        PecaJogador peca = jogador.peca;
        if (peca == null) yield break;

        int recuo = UnityEngine.Random.Range(1, 3); // 1 ou 2, com 50% de chance cada
        int casaDoErro = jogador.casaAtual;
        int casaDestino = Mathf.Max(0, casaDeOrigem - recuo);

        // A mola surge sob a peça.
        MolaErro mola = null;
        if (prefabMola != null)
        {
            mola = Instantiate(prefabMola, peca.PosicaoDosPes() + deslocamentoDaMola, prefabMola.transform.rotation);
            if (desenharMolaAbaixoDaPeca) DesenharAbaixoDaPeca(mola, peca);
        }
        else
        {
            Debug.LogWarning("[Tabuleiro] Nenhum prefab de mola definido: a peça será lançada sem a mola.", this);
        }

        bool voando = false;
        Action lancar = () =>
        {
            voando = true;
            MolaAcionada?.Invoke(jogador, casaDestino);

            // Quem estava na casa do erro volta ao centro; quem está na casa de destino abre espaço.
            ReposicionarOcupantes(casaDoErro, jogador, null);
            ReposicionarOcupantes(casaDestino, null, jogador);

            Vector3 destinoPes = PosicaoDeRepouso(jogador, casaDestino, null, jogador);
            StartCoroutine(RotinaCambalhota(peca, destinoPes, () => voando = false));
        };

        if (mola != null)
        {
            yield return mola.Tocar(lancar); // a mola anima e, no momento certo, lança a peça
            Destroy(mola.gameObject);
        }
        else
        {
            lancar();
        }

        while (voando) yield return null;

        jogador.casaAtual = casaDestino;
    }
    /// <summary>
    /// Evento da escada (GDD 2.2.1): surge uma escada na casa onde a peça parou, construída com
    /// brilhinho, e a peça sobe pulando por ela, avançando de 1 a 3 casas (sorteio uniforme).
    /// Use com "yield return", depois de ExecutarMovimento.
    /// </summary>
    public IEnumerator ExecutarEscada(Jogador jogador)
    {
        PecaJogador peca = jogador.peca;
        if (peca == null) yield break;

        if (prefabEscada == null)
        {
            Debug.LogWarning("[Tabuleiro] Nenhum prefab de escada definido.", this);
            yield break;
        }

        int origem = jogador.casaAtual;
        int maximo = Mathf.Min(3, casas.Count - origem); // não passa da casa final
        if (maximo <= 0) yield break;

        int avanco = UnityEngine.Random.Range(1, maximo + 1); // 1, 2 ou 3 com a mesma chance
        int casaDestino = origem + avanco;

        Vector3 pesInicio = peca.PosicaoDosPes();
        Vector3 pesFim = PosicaoDeRepouso(jogador, casaDestino, null, jogador);

        // 1) A escada é construída.
        EscadaEvento escada = Instantiate(prefabEscada);
        escada.Posicionar(pesInicio, pesFim, avanco);
        DesenharEscadaAbaixoDaPeca(escada, peca);
        TocarSomEscada();
        yield return escada.Construir();

        if (pausaAposConstruirEscada > 0f) yield return new WaitForSeconds(pausaAposConstruirEscada);

        // 2) A peça pula pelos degraus: cada pulo é um "tile" ao longo da escada.
        var destinos = new List<Vector3>(avanco);
        for (int k = 1; k <= avanco; k++)
            destinos.Add(k == avanco ? pesFim : Vector3.Lerp(pesInicio, pesFim, (float)k / avanco));

        yield return peca.CaminharPor(destinos,
            aoChegar: passo =>
            {
                if (passo == avanco - 1)
                {
                    jogador.casaAtual = casaDestino;
                    PecaChegouNaCasa?.Invoke(jogador, casaDestino);
                }
            },
            aoIniciarPasso: passo =>
            {
                if (passo == 0) ReposicionarOcupantes(origem, jogador, null);                 // quem ficou volta ao centro
                if (passo == avanco - 1) ReposicionarOcupantes(casaDestino, null, jogador);   // quem está no destino abre espaço
            });

        jogador.casaAtual = casaDestino;
        escada.Desfazer();
    }

    private void TocarSomEscada()
    {
        if (somEscada == null) return;

        fonteSons.pitch = 1f + UnityEngine.Random.Range(-variacaoPitchEscada, variacaoPitchEscada);
        fonteSons.PlayOneShot(somEscada, volumeEscada);
    }

    private static void DesenharEscadaAbaixoDaPeca(EscadaEvento escada, PecaJogador peca)
    {
        var spritesDaPeca = peca.GetComponentsInChildren<SpriteRenderer>();
        if (spritesDaPeca.Length == 0) return;

        int menorOrdem = int.MaxValue;
        foreach (var sprite in spritesDaPeca) menorOrdem = Mathf.Min(menorOrdem, sprite.sortingOrder);

        foreach (var sprite in escada.GetComponentsInChildren<SpriteRenderer>())
        {
            sprite.sortingLayerID = spritesDaPeca[0].sortingLayerID;
            sprite.sortingOrder = menorOrdem - 1;
        }
    }
    private IEnumerator RotinaCambalhota(PecaJogador peca, Vector3 destinoPes, Action aoTerminar)
    {
        yield return peca.LancarPara(destinoPes);
        aoTerminar?.Invoke();
    }

    private static void DesenharAbaixoDaPeca(MolaErro mola, PecaJogador peca)
    {
        var spritesDaPeca = peca.GetComponentsInChildren<SpriteRenderer>();
        if (spritesDaPeca.Length == 0) return;

        int menorOrdem = int.MaxValue;
        foreach (var sprite in spritesDaPeca) menorOrdem = Mathf.Min(menorOrdem, sprite.sortingOrder);

        foreach (var sprite in mola.GetComponentsInChildren<SpriteRenderer>())
        {
            sprite.sortingLayerID = spritesDaPeca[0].sortingLayerID;
            sprite.sortingOrder = menorOrdem - 1;
        }
    }

    /// <summary>
    /// Posição (dos pés) onde o jogador deve ficar parado na casa, dividindo o espaço com quem
    /// mais estiver lá. "ignorar" é tratado como se já tivesse saído; "incluir", como se já tivesse chegado.
    /// </summary>
    private Vector3 PosicaoDeRepouso(Jogador jogador, int casa, Jogador ignorar, Jogador incluir)
    {
        // Casa 0 = ponto de partida: cada peça fica onde foi colocada na cena.
        if (casa <= 0) return jogador.peca.PosicaoInicialDosPes;

        Vector3 pouso = casas[casa - 1].PosicaoDePouso;

        int total = 0;
        int indice = 0;
        foreach (var outro in jogadoresPartida)
        {
            bool naCasa = outro == incluir || (outro != ignorar && outro.casaAtual == casa);
            if (!naCasa) continue;

            if (outro == jogador) indice = total;
            total++;
        }

        if (total <= 1) return pouso;

        // Distribui as peças lado a lado, centralizadas na casa.
        float deslocamento = (indice - (total - 1) * 0.5f) * separacaoNaCasa;
        return pouso + eixoSeparacao.normalized * deslocamento;
    }

    /// <summary>Faz as peças que estão paradas na casa deslizarem para a posição certa.</summary>
    private void ReposicionarOcupantes(int casa, Jogador ignorar, Jogador incluir)
    {
        if (jogadoresPartida == null) return;

        foreach (var outro in jogadoresPartida)
        {
            if (outro == ignorar || outro == incluir) continue;
            if (outro.peca == null || outro.casaAtual != casa) continue;

            outro.peca.DeslizarPara(PosicaoDeRepouso(outro, casa, ignorar, incluir));
        }
    }

    /// <summary>Volta peças e casas ao estado inicial (usado ao reiniciar a partida).</summary>
    public void ResetarPartida(IReadOnlyList<Jogador> jogadores)
    {
        jogadoresPartida = jogadores;
        SelecaoAtiva = false;
        LimparSelecao();

        foreach (var jogador in jogadores)
        {
            if (jogador.peca != null) jogador.peca.IrParaInicio();
        }
    }

    // ---------- Leitura do ponteiro (mouse ou toque) ----------

    /// <summary>Lê mouse/toque pelo sistema de input ativo no projeto (novo Input System ou antigo).</summary>
    private bool LerPonteiro(out Vector2 posicao, out bool apertou, out bool soltou)
    {
#if ENABLE_INPUT_SYSTEM
        var ponteiro = UnityEngine.InputSystem.Pointer.current;
        if (ponteiro == null)
        {
            posicao = default;
            apertou = false;
            soltou = false;
            return false;
        }

        posicao = ponteiro.position.ReadValue();
        apertou = ponteiro.press.wasPressedThisFrame;
        soltou = ponteiro.press.wasReleasedThisFrame;
        return true;
#else
        if (Input.touchCount > 0)
        {
            Touch toque = Input.GetTouch(0);
            posicao = toque.position;
            apertou = toque.phase == TouchPhase.Began;
            soltou = toque.phase == TouchPhase.Ended || toque.phase == TouchPhase.Canceled;
            return true;
        }

        posicao = Input.mousePosition;
        apertou = Input.GetMouseButtonDown(0);
        soltou = Input.GetMouseButtonUp(0);
        return true;
#endif
    }

    /// <summary>
    /// Verdadeiro se há UI INTERATIVA (botão, roleta, qualquer coisa com handler de clique/arraste)
    /// sob o ponteiro. Imagens decorativas são ignoradas.
    /// </summary>
    private bool PonteiroSobreUIInterativa(Vector2 posicao)
    {
        var eventSystem = EventSystem.current;
        if (eventSystem == null) return false;

        var dados = new PointerEventData(eventSystem) { position = posicao };
        resultadosUI.Clear();
        eventSystem.RaycastAll(dados, resultadosUI);

        foreach (var resultado in resultadosUI)
        {
            if (!(resultado.module is GraphicRaycaster)) continue; // só UI

            GameObject objeto = resultado.gameObject;
            if (objeto == null) continue;

            if (ExecuteEvents.GetEventHandler<IPointerClickHandler>(objeto) != null ||
                ExecuteEvents.GetEventHandler<IPointerDownHandler>(objeto) != null ||
                ExecuteEvents.GetEventHandler<IDragHandler>(objeto) != null ||
                objeto.GetComponentInParent<Selectable>() != null)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Descobre qual tile está sob a posição da tela (Collider2D ou Collider 3D).</summary>
    private TileTabuleiro TileEm(Vector2 posicaoTela)
    {
        var cam = ObterCamera();
        if (cam == null) return null;

        // 2D: entre os colliders sobrepostos, escolhe o tile cujo centro está mais perto do toque.
        var ponto = cam.ScreenToWorldPoint(new Vector3(posicaoTela.x, posicaoTela.y, Mathf.Abs(cam.transform.position.z)));
        Vector2 ponto2D = ponto;

        TileTabuleiro melhor = null;
        float melhorDistancia = float.MaxValue;
        foreach (var collider in Physics2D.OverlapPointAll(ponto2D))
        {
            var tile = collider.GetComponentInParent<TileTabuleiro>();
            if (tile == null) continue;

            float distancia = ((Vector2)tile.transform.position - ponto2D).sqrMagnitude;
            if (distancia < melhorDistancia)
            {
                melhor = tile;
                melhorDistancia = distancia;
            }
        }
        if (melhor != null) return melhor;

        // 3D
        Ray raio = cam.ScreenPointToRay(posicaoTela);
        if (Physics.Raycast(raio, out RaycastHit hit))
            return hit.collider.GetComponentInParent<TileTabuleiro>();

        return null;
    }

    private Camera ObterCamera() => cameraDoTabuleiro != null ? cameraDoTabuleiro : Camera.main;

#if UNITY_EDITOR
    [ContextMenu("Preencher Casas com os Filhos Diretos")]
    private void PreencherCasasComFilhos()
    {
        Undo.RecordObject(this, "Preencher casas do tabuleiro");
        casas.Clear();

        foreach (Transform filho in transform)
        {
            var tile = filho.GetComponent<TileTabuleiro>();
            if (tile == null) tile = Undo.AddComponent<TileTabuleiro>(filho.gameObject);
            casas.Add(tile);
        }

        EditorUtility.SetDirty(this);
        Debug.Log("[Tabuleiro] " + casas.Count + " casas registradas, na ordem da hierarquia (o primeiro filho é a Casa 1).", this);
    }
#endif
}
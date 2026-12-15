using System;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Random = UnityEngine.Random;

/// <summary>
/// Roleta CIRCULAR com números de 0 a 9 representados por sprites de sinais de Libras.
/// - Os 10 itens ficam distribuídos em um círculo (36° entre cada um).
/// - O disco colorido de fundo (campo "Disco") gira junto com os itens.
/// - Gira com o dedo ou mouse arrastando em volta do centro (a roda do mouse NÃO controla mais).
/// - Sons: início do giro, "tic" a cada sinal que passa pelo topo (mais grave conforme desacelera) e aviso de fim.
/// - A ordem dos números é sorteada a cada round (StartRound).
/// - Inércia + snap: sempre para com um item exatamente na posição de seleção.
///
/// DICA DE ALINHAMENTO: selecione o objeto da roleta na Scene View. Os gizmos mostram
/// o círculo do raio e os 10 pontos onde as mãos vão ficar.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class RoletaLibras : MonoBehaviour,
    IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private const int Quantidade = 10;
    private const float PassoGraus = 360f / Quantidade;

    [Serializable]
    public struct AjusteItem
    {
        [Tooltip("Aproxima (-) ou afasta (+) esta mão do centro, em pixels.")]
        public float radial;
        [Tooltip("Gira esta mão em volta do centro, em graus.")]
        public float angular;
    }

    [Header("Sprites (índice do array = número que o sinal representa)")]
    [SerializeField] private Sprite[] spritesNumeros = new Sprite[Quantidade];

    [Header("Disco de fundo (gira junto com a roleta)")]
    [Tooltip("Arraste aqui o objeto 'Circle'. Ele deve ter pivot (0.5, 0.5), âncora no centro e posição (0,0).")]
    [SerializeField] private RectTransform disco;
    [Tooltip("Ajuste fino da rotação do disco para casar as fatias com as mãos.")]
    [SerializeField] private float ajusteRotacaoDisco = 0f;

    [Header("Round")]
    [Tooltip("Sorteia a ordem e inicia automaticamente no Start.")]
    [SerializeField] private bool iniciarAoComecar = true;

    [Header("Posicionamento das mãos")]
    [Tooltip("Distância do centro da roleta até o centro de cada mão.")]
    [SerializeField] private float raio = 250f;
    [SerializeField] private Vector2 tamanhoItem = new Vector2(140f, 140f);
    [Tooltip("Ângulo onde o item selecionado fica. 90 = topo, 0 = direita, -90 = embaixo, 180 = esquerda.")]
    [SerializeField] private float anguloSelecao = 90f;
    [Tooltip("Desloca o centro da roleta (caso o centro do disco não coincida com o do objeto).")]
    [SerializeField] private Vector2 deslocamentoCentro = Vector2.zero;
    [Tooltip("Gira TODAS as mãos em volta do centro, em graus (ajuste fino global).")]
    [SerializeField] private float ajusteAngularGlobal = 0f;
    [Tooltip("Ajuste individual por número (índice = número do sinal).")]
    [SerializeField] private AjusteItem[] ajustesPorNumero = new AjusteItem[Quantidade];

    [Header("Rotação dos sprites")]
    [Tooltip("Se ligado, as mãos giram junto com a roleta (o topo do sprite aponta para fora). Desligado, ficam sempre em pé.")]
    [SerializeField] private bool rotacionarItens = false;
    [Tooltip("Rotação extra aplicada a todos os sprites, em graus.")]
    [SerializeField] private float rotacaoExtraItens = 0f;

    [Header("Destaque do item selecionado")]
    [SerializeField] private float escalaSelecionado = 1.35f;
    [SerializeField, Range(0.3f, 1.5f)] private float escalaNormal = 0.9f;
    [SerializeField, Range(0f, 1f)] private float alphaNormal = 0.6f;

    [Header("Entrada")]
    [Tooltip("Distância mínima do centro para o arraste angular funcionar (evita giro louco no meio).")]
    [SerializeField] private float zonaMortaCentro = 30f;

    [Header("Física")]
    [Tooltip("Quanto maior, mais rápido a inércia para.")]
    [SerializeField] private float atrito = 3.5f;
    [SerializeField] private float velocidadeMaxima = 20f;      // itens por segundo
    [SerializeField] private float velocidadeParaSnap = 1.2f;   // abaixo disso, encaixa no item
    [SerializeField] private float tempoSnap = 0.15f;

    [Header("Sons")]
    [Tooltip("Grupo do Audio Mixer por onde os sons da roleta saem (ex.: SFX). Vazio = saída padrão, sem mixer.")]
    [SerializeField] private AudioMixerGroup grupoMixer;
    [Tooltip("Toca toda vez que um sinal passa pelo ponto de seleção (topo).")]
    [SerializeField] private AudioClip somTick;
    [Tooltip("Toca quando a roleta começa a girar.")]
    [SerializeField] private AudioClip somInicio;
    [Tooltip("Toca um pouco antes da roleta terminar de parar.")]
    [SerializeField] private AudioClip somFim;
    [SerializeField, Range(0f, 1f)] private float volumeTick = 0.7f;
    [SerializeField, Range(0f, 1f)] private float volumeInicio = 1f;
    [SerializeField, Range(0f, 1f)] private float volumeFim = 1f;
    [Tooltip("Pitch do tick quando a roleta está quase parando (mais grave).")]
    [SerializeField, Range(0.5f, 1f)] private float pitchLento = 0.8f;
    [Tooltip("Pitch do tick na velocidade de referência (normal).")]
    [SerializeField, Range(0.8f, 1.5f)] private float pitchRapido = 1f;
    [Tooltip("Velocidade (itens/s) a partir da qual o pitch já é o normal.")]
    [SerializeField] private float velocidadeReferenciaPitch = 12f;
    [Tooltip("Quando a velocidade cai abaixo disso (itens/s), toca o som de fim. Use um valor maior que 'Velocidade Para Snap'.")]
    [SerializeField] private float velocidadeSomFim = 3f;

    [Header("Ponteiro (setinha que balança quando um sinal passa)")]
    [Tooltip("Arraste aqui a setinha (RectTransform) que aponta para baixo, no topo da roleta.")]
    [SerializeField] private RectTransform ponteiro;
    [Tooltip("Se ligado, o script muda o pivot da setinha para o valor abaixo (mantendo ela no mesmo lugar visualmente).")]
    [SerializeField] private bool ajustarPivotDoPonteiro = true;
    [Tooltip("Ponto em que a setinha gira. (0.5, 1) = meio da borda de CIMA, onde ela fica 'presa'; a ponta embaixo balança.")]
    [SerializeField] private Vector2 pivotDoPonteiro = new Vector2(0.5f, 1f);
    [Tooltip("Força do empurrão que cada sinal dá na setinha (graus por segundo).")]
    [SerializeField] private float impulsoPonteiro = 400f;
    [Tooltip("Quanto maior, mais rápido a setinha volta para a posição de repouso.")]
    [SerializeField] private float rigidezPonteiro = 400f;
    [Tooltip("Quanto maior, menos a setinha balança de um lado para o outro ao voltar.")]
    [SerializeField] private float amortecimentoPonteiro = 18f;
    [Tooltip("Inclinação máxima da setinha, em graus.")]
    [SerializeField] private float anguloMaximoPonteiro = 40f;
    [Tooltip("Marque se a setinha estiver sendo empurrada para o lado errado.")]
    [SerializeField] private bool inverterSentidoPonteiro = false;

    [Header("Eventos")]
    [Tooltip("Dispara toda vez que o número da posição de seleção muda (enquanto gira).")]
    public UnityEvent<int> aoMudarNumero;
    [Tooltip("Dispara quando a roleta para completamente em um número.")]
    public UnityEvent<int> aoParar;

    // ---------- Estado ----------
    private RectTransform rt;
    private Image[] itens;
    private int[] ordem = new int[Quantidade];   // ordem[posicaoNaRoleta] = numero
    private float scrollPos;                     // posição contínua (em "itens"); 1 = 36°
    private float velocidade;                    // itens por segundo
    private float alvo, velSnap;
    private bool temAlvo, arrastando, aguardandoParar, construido;
    private int ultimoIndice = -1;
    private float ultimoAnguloPonteiro;
    private bool interagivel = true;
    private CanvasGroup grupoCanvas;
    private AudioSource fonteTick, fonteEfeitos;
    private bool giroAtivo, somFimTocado;
    private float anguloPonteiro, velAngularPonteiro, rotacaoBasePonteiro;

    /// <summary>
    /// Quando falso, a roleta ignora toques E deixa de bloquear o raycast (não atrapalha
    /// o toque no que estiver atrás dela, como o tabuleiro).
    /// </summary>
    public bool Interagivel
    {
        get => interagivel;
        set
        {
            interagivel = value;
            if (grupoCanvas != null) grupoCanvas.blocksRaycasts = value;
        }
    }
    public int[] Ordem => (int[])ordem.Clone();

    /// <summary>Número que está na posição de seleção agora.</summary>
    public int NumeroAtual => ordem[Indice(Mathf.RoundToInt(scrollPos))];

    // ---------- Ciclo de vida ----------
    private void OnValidate()
    {
        if (ajustesPorNumero == null || ajustesPorNumero.Length != Quantidade)
            Array.Resize(ref ajustesPorNumero, Quantidade);
    }

    private void Awake()
    {
        rt = GetComponent<RectTransform>();

        grupoCanvas = GetComponent<CanvasGroup>();
        if (grupoCanvas == null) grupoCanvas = gameObject.AddComponent<CanvasGroup>();
        grupoCanvas.blocksRaycasts = interagivel;

        // Precisa de um Graphic para receber toque/mouse.
        if (GetComponent<Graphic>() == null)
        {
            var img = gameObject.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);
        }

        // Se não arrastou o disco, tenta achar um filho chamado "Circle".
        if (disco == null)
        {
            var t = transform.Find("Circle");
            if (t != null) disco = t as RectTransform;
        }

        if (spritesNumeros == null || spritesNumeros.Length != Quantidade)
            Debug.LogWarning("[RoletaLibras] O array spritesNumeros precisa ter exatamente 10 sprites.");

        if (ajustesPorNumero == null || ajustesPorNumero.Length != Quantidade)
            Array.Resize(ref ajustesPorNumero, Quantidade);

        fonteTick = gameObject.AddComponent<AudioSource>();
        fonteTick.playOnAwake = false;
        fonteTick.outputAudioMixerGroup = grupoMixer;
        fonteEfeitos = gameObject.AddComponent<AudioSource>();
        fonteEfeitos.playOnAwake = false;
        fonteEfeitos.outputAudioMixerGroup = grupoMixer;

        PrepararPonteiro();

        ConstruirItens();
    }

    private void Start()
    {
        if (iniciarAoComecar) StartRound();
        else AtualizarVisual();
    }

    private void Update()
    {
        if (!construido) return;
        float dt = Time.unscaledDeltaTime;

        if (arrastando)
        {
            // posição controlada pelo OnDrag
        }
        else if (temAlvo)
        {
            scrollPos = Mathf.SmoothDamp(scrollPos, alvo, ref velSnap, tempoSnap, Mathf.Infinity, dt);
            if (Mathf.Abs(scrollPos - alvo) < 0.002f) Assentar();
        }
        else if (Mathf.Abs(velocidade) > 0.001f)
        {
            scrollPos += velocidade * dt;
            velocidade *= Mathf.Exp(-atrito * dt);
            if (giroAtivo && !somFimTocado && Mathf.Abs(velocidade) < velocidadeSomFim) TocarFim();
            if (Mathf.Abs(velocidade) < velocidadeParaSnap) IrParaMaisProximo();
        }

        AtualizarVisual();
        AtualizarPonteiro(dt);
    }

    // ---------- API pública ----------

    /// <summary>Sorteia uma nova ordem para os números 0-9 e reinicia a roleta.</summary>
    public void StartRound()
    {
        arrastando = false;
        // Fisher-Yates
        for (int i = 0; i < Quantidade; i++) ordem[i] = i;
        for (int i = Quantidade - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (ordem[i], ordem[j]) = (ordem[j], ordem[i]);
        }

        for (int i = 0; i < Quantidade; i++)
            itens[i].sprite = SpriteDoNumero(ordem[i]);

        scrollPos = Random.Range(0, Quantidade);
        velocidade = 0f;
        temAlvo = false;
        aguardandoParar = false;
        giroAtivo = false;
        ultimoIndice = -1;
        Interagivel = true;
        AtualizarVisual();
    }

    /// <summary>Gira até um número específico (ex.: para dicas ou animação).</summary>
    public void IrParaNumero(int numero)
    {
        int posicao = Array.IndexOf(ordem, numero);
        if (posicao < 0) return;

        // escolhe o caminho mais curto no círculo
        float atual = Mathf.Round(scrollPos);
        float diff = Mathf.Repeat(posicao - atual + Quantidade / 2f, Quantidade) - Quantidade / 2f;
        alvo = atual + diff;
        temAlvo = true;
        velocidade = 0f;
        aguardandoParar = true;
    }

    // ---------- Entrada (toque + mouse) ----------
    public void OnPointerDown(PointerEventData e)
    {
        if (!Interagivel) return;
        // tocar para parar a inércia
        velocidade = 0f;
        temAlvo = false;
    }

    public void OnBeginDrag(PointerEventData e)
    {
        if (!Interagivel) return;
        arrastando = true;
        temAlvo = false;
        velocidade = 0f;
        AnguloDoPonteiro(e, out ultimoAnguloPonteiro);

        giroAtivo = true;
        somFimTocado = false;
        if (somInicio != null) fonteEfeitos.PlayOneShot(somInicio, volumeInicio);
    }

    public void OnDrag(PointerEventData e)
    {
        if (!arrastando) return;
        if (!AnguloDoPonteiro(e, out float angulo)) return; // dentro da zona morta: ignora

        // quanto o ponteiro girou em volta do centro desde o último evento
        float deltaGraus = Mathf.DeltaAngle(ultimoAnguloPonteiro, angulo);
        ultimoAnguloPonteiro = angulo;

        float deltaItens = deltaGraus / PassoGraus;
        scrollPos += deltaItens;

        float dt = Mathf.Max(Time.unscaledDeltaTime, 1f / 120f);
        velocidade = Mathf.Lerp(velocidade, deltaItens / dt, 0.4f);
        velocidade = Mathf.Clamp(velocidade, -velocidadeMaxima, velocidadeMaxima);
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (!arrastando) return;
        arrastando = false;
        aguardandoParar = true;

        if (Mathf.Abs(velocidade) < velocidadeParaSnap) IrParaMaisProximo();
    }

    // ---------- Internos ----------
    private void ConstruirItens()
    {
        itens = new Image[Quantidade];
        for (int i = 0; i < Quantidade; i++)
        {
            var go = new GameObject("Item_" + i, typeof(RectTransform), typeof(Image));
            var r = go.GetComponent<RectTransform>();
            r.SetParent(transform, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.sizeDelta = tamanhoItem;

            var img = go.GetComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            itens[i] = img;
        }

        for (int i = 0; i < Quantidade; i++) ordem[i] = i;
        construido = true;
    }

    private void AtualizarVisual()
    {
        // Disco de fundo: gira exatamente o mesmo tanto que os itens.
        // Com scrollPos = 0 e anguloSelecao = 90, a fatia 0 deve estar no topo (rotação 0).
        if (disco != null)
        {
            float rotDisco = (anguloSelecao - 90f) + scrollPos * PassoGraus + ajusteRotacaoDisco;
            disco.localRotation = Quaternion.Euler(0f, 0f, rotDisco);
        }

        for (int i = 0; i < Quantidade; i++)
        {
            int numero = ordem[i];
            AjusteItem aj = ajustesPorNumero[numero];

            // posição angular do item: gira junto com scrollPos (anti-horário)
            float anguloBase = anguloSelecao + (scrollPos - i) * PassoGraus;
            float anguloItem = anguloBase + ajusteAngularGlobal + aj.angular;
            float raioItem = raio + aj.radial;
            float rad = anguloItem * Mathf.Deg2Rad;

            // proximidade da posição de seleção: 0 = exatamente na seleção, 1 = a 1 item ou mais
            float dist = Mathf.Clamp01(Mathf.Abs(Wrap(i - scrollPos)));
            float escala = Mathf.Lerp(escalaSelecionado, escalaNormal, dist);
            float alpha = Mathf.Lerp(1f, alphaNormal, dist);

            var img = itens[i];
            var r = img.rectTransform;
            r.anchoredPosition = deslocamentoCentro + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * raioItem;
            r.localScale = new Vector3(escala, escala, 1f);
            r.localRotation = Quaternion.Euler(0f, 0f,
                (rotacionarItens ? anguloItem - 90f : 0f) + rotacaoExtraItens);
            img.color = new Color(1f, 1f, 1f, alpha);
        }

        int indice = Indice(Mathf.RoundToInt(scrollPos));
        if (indice != ultimoIndice)
        {
            if (ultimoIndice != -1)
            {
                TocarTick();
                EmpurrarPonteiro(Mathf.RoundToInt(Wrap(indice - ultimoIndice)));
            }
            ultimoIndice = indice;
            itens[indice].transform.SetAsLastSibling(); // item selecionado desenhado por cima
            aoMudarNumero?.Invoke(ordem[indice]);
        }
    }

    internal int NumeroTutorial = -1;

    internal Vector3 GuiaTutorial(float angulo) => ((RectTransform)transform).TransformPoint(
        deslocamentoCentro + raio * new Vector2(Mathf.Cos(angulo), Mathf.Sin(angulo)));

    private void IrParaMaisProximo()
    {
        if (giroAtivo && !somFimTocado) TocarFim();
        if (NumeroTutorial >= 0)
        {
            IrParaNumero(NumeroTutorial);
            return;
        }
        alvo = Mathf.Round(scrollPos + velocidade * 0.1f);
        temAlvo = true;
        velocidade = 0f;
    }

    private void Assentar()
    {
        scrollPos = Mathf.Repeat(alvo, Quantidade); // normaliza para não crescer infinitamente
        temAlvo = false;
        velocidade = 0f;
        velSnap = 0f;
        giroAtivo = false;

        if (aguardandoParar)
        {
            aguardandoParar = false;
            aoParar?.Invoke(NumeroAtual);
        }
    }

    // ---------- Ponteiro ----------
    private void PrepararPonteiro()
    {
        if (ponteiro == null) return;

        if (ajustarPivotDoPonteiro)
        {
            // Troca o pivot sem a setinha "pular" de lugar: compensa a posição pelo deslocamento do pivot.
            Vector2 delta = pivotDoPonteiro - ponteiro.pivot;
            Vector2 tamanho = ponteiro.rect.size;
            Vector3 escala = ponteiro.localScale;
            Vector2 deslocamento = new Vector2(delta.x * tamanho.x * escala.x, delta.y * tamanho.y * escala.y);

            ponteiro.pivot = pivotDoPonteiro;
            ponteiro.anchoredPosition += (Vector2)(ponteiro.localRotation * deslocamento);
        }

        rotacaoBasePonteiro = ponteiro.localEulerAngles.z;
    }

    /// <summary>"passo" > 0: a roleta girou no sentido de aumentar scrollPos (itens passam para a esquerda no topo).</summary>
    private void EmpurrarPonteiro(int passo)
    {
        if (ponteiro == null || passo == 0) return;

        // Item passando para a esquerda empurra a ponta (embaixo do pivot) para a esquerda = rotação negativa.
        float sinal = -Mathf.Sign(passo) * (inverterSentidoPonteiro ? -1f : 1f);
        velAngularPonteiro += sinal * impulsoPonteiro;
    }

    private void AtualizarPonteiro(float dt)
    {
        if (ponteiro == null) return;

        dt = Mathf.Min(dt, 1f / 30f); // evita instabilidade em quedas de FPS

        // Mola amortecida: puxa a setinha de volta para 0°.
        float aceleracao = -rigidezPonteiro * anguloPonteiro - amortecimentoPonteiro * velAngularPonteiro;
        velAngularPonteiro += aceleracao * dt;
        anguloPonteiro += velAngularPonteiro * dt;

        if (Mathf.Abs(anguloPonteiro) > anguloMaximoPonteiro)
        {
            float lado = Mathf.Sign(anguloPonteiro);
            anguloPonteiro = lado * anguloMaximoPonteiro;
            if (velAngularPonteiro * lado > 0f) velAngularPonteiro = 0f;
        }

        ponteiro.localRotation = Quaternion.Euler(0f, 0f, rotacaoBasePonteiro + anguloPonteiro);
    }

    // ---------- Sons ----------
    private void TocarTick()
    {
        if (somTick == null) return;

        // Durante o snap final a roleta já está lenta: usa o pitch mais grave.
        float v = temAlvo ? 0f : Mathf.Abs(velocidade);
        float t = Mathf.Clamp01(v / Mathf.Max(0.01f, velocidadeReferenciaPitch));
        fonteTick.pitch = Mathf.Lerp(pitchLento, pitchRapido, t);
        fonteTick.PlayOneShot(somTick, volumeTick);
    }

    private void TocarFim()
    {
        somFimTocado = true;
        if (somFim != null) fonteEfeitos.PlayOneShot(somFim, volumeFim);
    }

    /// <summary>Ângulo (graus) do ponteiro em relação ao centro da roleta. Retorna false se estiver na zona morta.</summary>
    private bool AnguloDoPonteiro(PointerEventData e, out float angulo)
    {
        angulo = 0f;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out Vector2 p))
            return false;

        Vector2 v = p - (rt.rect.center + deslocamentoCentro);
        if (v.magnitude < zonaMortaCentro) return false;

        angulo = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
        return true;
    }

    internal Sprite SpriteDoNumero(int numero) =>
        (spritesNumeros != null && numero >= 0 && numero < spritesNumeros.Length) ? spritesNumeros[numero] : null;

    private static int Indice(int v) => ((v % Quantidade) + Quantidade) % Quantidade;

    private static float Wrap(float v)
    {
        float meio = Quantidade / 2f;
        return Mathf.Repeat(v + meio, Quantidade) - meio;
    }

    // ---------- Gizmos: ajudam a alinhar as mãos com as fatias na Scene View ----------
    private void OnDrawGizmosSelected()
    {
        var r = GetComponent<RectTransform>();
        if (r == null) return;

        Vector2 centro = r.rect.center + deslocamentoCentro;
        Gizmos.color = new Color(1f, 1f, 1f, 0.8f);

        // círculo do raio
        const int seg = 64;
        Vector3 anterior = r.TransformPoint(centro + new Vector2(raio, 0f));
        for (int s = 1; s <= seg; s++)
        {
            float a = s * Mathf.PI * 2f / seg;
            Vector3 atual = r.TransformPoint(centro + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * raio);
            Gizmos.DrawLine(anterior, atual);
            anterior = atual;
        }

        // os 10 pontos onde as mãos vão ficar quando a roleta estiver parada
        Gizmos.color = Color.yellow;
        float tam = Mathf.Max(tamanhoItem.x, tamanhoItem.y) * 0.08f * r.lossyScale.x;
        for (int k = 0; k < Quantidade; k++)
        {
            float a = (anguloSelecao - k * PassoGraus + ajusteAngularGlobal) * Mathf.Deg2Rad;
            Vector3 p = r.TransformPoint(centro + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * raio);
            Gizmos.DrawWireSphere(p, tam);
            Gizmos.DrawLine(r.TransformPoint(centro), p);
        }
    }
}

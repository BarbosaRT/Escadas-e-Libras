using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Peça (boneco) de um jogador no tabuleiro.
/// - Pinta o corpo com a cor do jogador (funciona com SpriteRenderer 2D e com Renderers 3D).
/// - Mostra um contorno preto durante o destaque de turno (GDD 2.1).
/// - Caminha de casa em casa dando pulinhos e balançando de um lado para o outro.
/// - Usa um PONTO DOS PÉS como pivot: é ele que pousa no centro de cada casa, e o balanço e a
///   esticada giram em torno dele (a peça "gira nos pés", não no centro do sprite).
///
/// A posição inicial da peça é onde você a deixou na cena. Não coloque Collider na peça,
/// senão ela pode bloquear o toque nos tiles.
/// </summary>
public class PecaJogador : MonoBehaviour
{
    [Header("Pivot (pés da peça)")]
    [Tooltip("Objeto (de preferência filho da peça) posicionado nos pés. Ele pousa no centro de cada casa e é o pivot do balanço. Vazio = usa a origem da peça.")]
    [SerializeField] private Transform pontoDosPes;
    [SerializeField] private float tamanhoGizmo = 0.08f;

    [Header("Corpo (será pintado com a cor do jogador)")]
    [SerializeField] private CatalogoPersonagens catalogo;
    [SerializeField] private Renderer[] renderersCorpo;

    [Header("Contorno da peça")]
    [SerializeField] private Material materialContorno;
    private SpriteRenderer[] contornos;

    [Header("Movimento pelo tabuleiro")]
    [Tooltip("Tempo de cada passo (de uma casa para a seguinte).")]
    [SerializeField] private float duracaoPasso = 0.35f;
    [SerializeField] private float pausaEntrePassos = 0.05f;
    [Tooltip("Altura do pulinho, em unidades do mundo. Ajuste conforme a escala do seu tabuleiro.")]
    [SerializeField] private float alturaPulo = 0.25f;
    [SerializeField] private Vector3 eixoPulo = Vector3.up;
    [Tooltip("Inclinação máxima para cada lado durante o passo, em graus.")]
    [SerializeField] private float anguloBalanco = 12f;
    [Tooltip("Eixo do balanço. Em jogo 2D use Z (0, 0, 1).")]
    [SerializeField] private Vector3 eixoBalanco = Vector3.forward;
    [Tooltip("Quantas oscilações (esquerda-direita) em cada passo.")]
    [SerializeField, Range(0.5f, 3f)] private float balancosPorPasso = 1f;
    [Tooltip("Estica a peça no ar e achata ao pousar. 0 = sem efeito.")]
    [SerializeField, Range(0f, 0.3f)] private float esticarNoPulo = 0.1f;

    [Header("Som dos passos")]
    [Tooltip("Grupo do Audio Mixer por onde os passos saem (ex.: SFX). Vazio = saída padrão, sem mixer.")]
    [SerializeField] private AudioMixerGroup grupoMixer;
    [Tooltip("Sons de passo. Se houver mais de um, sorteia um a cada passo (sem repetir o anterior).")]
    [SerializeField] private AudioClip[] sonsDePasso;
    [SerializeField, Range(0f, 1f)] private float volumePasso = 0.8f;
    [Tooltip("Pitch médio do passo.")]
    [SerializeField, Range(0.5f, 1.5f)] private float pitchBasePasso = 1f;
    [Tooltip("Variação aleatória do pitch para cada lado (ex.: 0.08 = entre 0.92 e 1.08 com base 1).")]
    [SerializeField, Range(0f, 0.3f)] private float variacaoPitchPasso = 0.08f;

    [Header("Ao dividir a casa com outro jogador")]
    [Tooltip("Duração do pequeno deslize quando a peça abre espaço ou volta para o centro da casa.")]
    [SerializeField] private float duracaoDeslize = 0.3f;

    [Header("Cambalhota (quando o jogador erra)")]
    [Tooltip("Duração total do voo, do trampolim até a casa de chegada.")]
    [SerializeField] private float duracaoCambalhota = 1.1f;
    [Tooltip("Altura máxima do voo, em unidades do mundo.")]
    [SerializeField] private float alturaCambalhota = 2f;
    [Tooltip("Quanto a peça cresce no ponto mais alto (efeito de vir em direção à câmera). 1 = não cresce.")]
    [SerializeField] private float escalaMaximaNoVoo = 2.8f;
    [Tooltip("Quantas voltas completas a peça dá no ar.")]
    [SerializeField, Range(1, 4)] private int voltasNoAr = 1;
    [Tooltip("Inverte o sentido da cambalhota.")]
    [SerializeField] private bool inverterCambalhota = false;
    [Tooltip("Soma à ordem de desenho da peça durante o voo, para ela passar por cima de tudo.")]
    [SerializeField] private int bonusOrdemNoVoo = 100;
    private SpriteRenderer sombraDoVoo;
    private Texture2D texturaSombraDoVoo;
    [Header("Comemoração (vitória)")]
    [Tooltip("Duração de cada pulo. Maior = mais calmo.")]
    [SerializeField] private float duracaoPuloComemoracao = 0.7f;
    [Tooltip("Pausa no chão entre um pulo e outro.")]
    [SerializeField] private float pausaEntrePulosComemoracao = 0.35f;
    [Tooltip("Quanto do balanço normal é usado na comemoração (0 = sem balanço).")]
    [SerializeField, Range(0f, 1f)] private float balancoComemoracao = 0.4f;
    /// <summary>Quanto do pulinho/esticada é usado no deslize (comparado a um passo normal).</summary>
    private const float FatorDoDeslize = 0.4f;

    public Jogador Jogador { get; private set; }

    /// <summary>Posição dos pés no ponto de partida (onde a peça foi colocada na cena).</summary>
    public Vector3 PosicaoInicialDosPes { get; private set; }

    private static readonly int IdCor = Shader.PropertyToID("_Color");
    private static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");

    private MaterialPropertyBlock bloco;
    private Coroutine rotinaComemoracao;
    private Quaternion rotacaoBase;
    private Vector3 escalaBase;
    private float? alturaCameraEmVoo;
    public float AlturaCamera => alturaCameraEmVoo ?? transform.position.y;

    private static float FatorDistancia(Vector3 inicio, Vector3 fim, float referencia)
    {
        return Mathf.Clamp(Mathf.Sqrt(Vector3.Distance(inicio, fim) / referencia), 0.55f, 1.6f);
    }
    private Vector3 pesLocal; // posição dos pés no espaço local da peça (sem escala)
    private Coroutine rotinaDeslize;
    private Vector3 centroLocal; // centro do corpo no espaço local (a cambalhota gira em torno dele)
    private SpriteRenderer[] spritesDaPeca;
    private int[] ordensOriginais;
    private bool ordemElevada;
    private AudioSource fontePassos;
    private int ultimoSomPasso = -1;

    private void Awake()
    {
        bloco = new MaterialPropertyBlock();

        fontePassos = gameObject.AddComponent<AudioSource>();
        fontePassos.playOnAwake = false;
        fontePassos.spatialBlend = 0f; // 2D: o volume não depende da distância da câmera
        fontePassos.outputAudioMixerGroup = grupoMixer;

        rotacaoBase = transform.rotation;
        escalaBase = transform.localScale;

        pesLocal = pontoDosPes != null ? transform.InverseTransformPoint(pontoDosPes.position) : Vector3.zero;
        // Centro do corpo: a cambalhota gira em torno dele (sem corpo definido, usa os pés).
        centroLocal = pesLocal;
        if (renderersCorpo != null && renderersCorpo.Length > 0)
        {
            bool encontrou = false;
            Bounds limites = new Bounds();
            foreach (var r in renderersCorpo)
            {
                if (r == null) continue;
                if (!encontrou) { limites = r.bounds; encontrou = true; }
                else limites.Encapsulate(r.bounds);
            }
            if (encontrou) centroLocal = transform.InverseTransformPoint(limites.center);
        }

        PosicaoInicialDosPes = PosicaoDosPes();
    }

    // ---------- Jogador / aparência ----------

    /// <summary>Liga esta peça a um jogador e aplica a cor dele.</summary>
    public void Configurar(Jogador jogador)
    {
        Jogador = jogador;
        jogador.peca = this;

        if (catalogo != null)
        {
            // As camadas já existem na cena, inclusive os dois recortes opcionais.
            var corpo = (SpriteRenderer)renderersCorpo[0];
            float escalaArte = corpo.transform.localScale.x / corpo.sprite.pixelsPerUnit;
            int i = 0;
            foreach (var (sprite, centro, cor, _) in catalogo.Montar(jogador.aparencia, jogador.UnityColor))
            {
                var parte = (SpriteRenderer)renderersCorpo[i++];
                parte.enabled = true;
                parte.sprite = sprite;
                parte.color = cor;
                parte.transform.localPosition = pesLocal + (Vector3)(centro + sprite.pivot - sprite.rect.size * 0.5f) * escalaArte;
            }
            while (i < renderersCorpo.Length) renderersCorpo[i++].enabled = false;
            centroLocal = pesLocal + Vector3.up * (599f * escalaArte / 2);
        }
        else Pintar(renderersCorpo, jogador.UnityColor);
        PrepararContornos();
        DefinirDestaque(false);
    }

    /// <summary>Mostra os contornos da peça que deve ser movimentada.</summary>
    public void DefinirDestaque(bool ativo)
    {
        if (contornos == null) return;
        for (int i = 0; i < contornos.Length; i++)
        {
            var borda = contornos[i];
            if (borda == null) continue;

            borda.enabled = ativo && renderersCorpo[i] is SpriteRenderer parte && parte.enabled && parte.sprite != null;
        }
    }

    // Mantém todas as silhuetas atrás da arte do personagem.
    private void PrepararContornos()
    {
        if (materialContorno == null || renderersCorpo == null) return;
        contornos ??= new SpriteRenderer[renderersCorpo.Length];
        int ordem = int.MaxValue;
        foreach (var parte in renderersCorpo)
            if (parte != null) ordem = Mathf.Min(ordem, parte.sortingOrder);

        for (int i = 0; i < renderersCorpo.Length; i++)
        {
            if (!(renderersCorpo[i] is SpriteRenderer parte) || !parte.enabled || parte.sprite == null) continue;
            var borda = contornos[i];
            if (borda == null)
            {
                borda = new GameObject("Contorno").AddComponent<SpriteRenderer>();
                contornos[i] = borda;
                borda.gameObject.layer = parte.gameObject.layer;
                borda.transform.SetParent(parte.transform, false);
                borda.sharedMaterial = materialContorno;
            }
            else Destroy(borda.sprite);

            var sprite = parte.sprite;
            var textura = sprite.texture;
            var r = sprite.rect;
            const float margem = 160f;
            var area = Rect.MinMaxRect(Mathf.Max(0, r.xMin - margem), Mathf.Max(0, r.yMin - margem),
                Mathf.Min(textura.width, r.xMax + margem), Mathf.Min(textura.height, r.yMax + margem));
            Vector2 pivot = (r.min + sprite.pivot - area.min) / area.size;
            borda.sprite = Sprite.Create(textura, area, pivot, sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            borda.flipX = parte.flipX;
            borda.flipY = parte.flipY;
            borda.sortingLayerID = parte.sortingLayerID;
            borda.sortingOrder = ordem - 1;
            bloco.Clear();
            bloco.SetVector("_Recorte", new Vector4(r.xMin / textura.width, r.yMin / textura.height,
                r.xMax / textura.width, r.yMax / textura.height));
            borda.SetPropertyBlock(bloco);
        }
    }

    private void OnDestroy()
    {
        if (sombraDoVoo != null)
        {
            Destroy(sombraDoVoo.sprite);
            Destroy(sombraDoVoo.gameObject);
            Destroy(texturaSombraDoVoo);
        }

        if (contornos == null) return;
        foreach (var borda in contornos)
            if (borda != null && borda.sprite != null) Destroy(borda.sprite);
    }
    // ---------- Posição dos pés ----------

    /// <summary>Posição atual dos pés da peça no mundo.</summary>
    public Vector3 PosicaoDosPes() => transform.position + DeslocamentoDosPes(transform.rotation, transform.localScale);

    /// <summary>Distância (no mundo) da origem da peça até os pés, para uma rotação e escala dadas.</summary>
    private Vector3 DeslocamentoDosPes(Quaternion rotacao, Vector3 escalaLocal)
    {
        Vector3 escalaPai = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
        return rotacao * Vector3.Scale(pesLocal, Vector3.Scale(escalaLocal, escalaPai));
    }

    /// <summary>
    /// Posiciona a peça de modo que os PÉS fiquem em "posChao", com rotação e escala aplicadas
    /// em torno dos pés. "arco" (0 a 1) é a altura do pulo; "fatorAltura" reduz o efeito.
    /// </summary>
    private void AplicarPose(Vector3 posChao, float arco, float fatorAltura, float balancoGraus)
    {
        Quaternion rotacao = Quaternion.AngleAxis(balancoGraus, eixoBalanco) * rotacaoBase;

        float esticar = arco * esticarNoPulo * fatorAltura;
        Vector3 escala = new Vector3(
            escalaBase.x * (1f - esticar * 0.5f),
            escalaBase.y * (1f + esticar),
            escalaBase.z);

        Vector3 pes = posChao + eixoPulo.normalized * (arco * alturaPulo * fatorAltura);

        transform.SetPositionAndRotation(pes - DeslocamentoDosPes(rotacao, escala), rotacao);
        transform.localScale = escala;
    }

    // ---------- Movimento ----------

    /// <summary>Volta a peça para o ponto de partida (onde foi colocada na cena).</summary>
    public void IrParaInicio()
    {
        PararComemoracao();
        PararDeslize();
        alturaCameraEmVoo = null;
        AplicarOrdemNoVoo(false);
        AplicarPose(PosicaoInicialDosPes, 0f, 0f, 0f);
    }

    /// <summary>
    /// Caminha por cada destino (posição dos PÉS), um passo por vez, com pulinho e balanço lateral.
    /// "aoIniciarPasso" e "aoChegar" recebem o índice (0, 1, 2...) do passo.
    /// Use com "yield return".
    /// </summary>
    public IEnumerator CaminharPor(IReadOnlyList<Vector3> destinos, Action<int> aoChegar = null,
        Action<int> aoIniciarPasso = null, bool chegadaFinal = false)
    {
        PararDeslize();

        for (int i = 0; i < destinos.Count; i++)
        {
            aoIniciarPasso?.Invoke(i);

            Vector3 inicio = PosicaoDosPes();
            Vector3 fim = destinos[i];
            float alturaPasso = FatorDistancia(inicio, fim, 1f);
            float sinal = (i % 2 == 0) ? 1f : -1f; // alterna o lado do balanço a cada passo

            float duracao = Mathf.Max(0.05f, duracaoPasso);
            for (float t = 0f; t < duracao; t += Time.deltaTime)
            {
                float p = t / duracao;
                float arco = Mathf.Sin(p * Mathf.PI);

                // Balanço: começa e termina em pé (arco = 0) e vai de um lado ao outro no meio do passo.
                float balanco = Mathf.Sin(p * Mathf.PI * 2f * balancosPorPasso) * arco * anguloBalanco * sinal;

                AplicarPose(Vector3.Lerp(inicio, fim, p), arco, alturaPasso, balanco);
                yield return null;
            }

            AplicarPose(fim, 0f, 1f, 0f);
            TocarPasso();
            aoChegar?.Invoke(i);

            // No último pouso vencedor, o primeiro pulo de comemoração substitui o balanço.
            if (chegadaFinal && i == destinos.Count - 1) yield break;
            if (pausaEntrePassos > 0f) yield return new WaitForSeconds(pausaEntrePassos);
        }

        yield return Assentar();
    }

    /// <summary>Toca o som de passo (ao pousar em cada casa) com uma pequena variação de pitch.</summary>
    private void TocarPasso()
    {
        if (sonsDePasso == null || sonsDePasso.Length == 0) return;

        int indice = UnityEngine.Random.Range(0, sonsDePasso.Length);
        if (sonsDePasso.Length > 1 && indice == ultimoSomPasso)
            indice = (indice + 1 + UnityEngine.Random.Range(0, sonsDePasso.Length - 1)) % sonsDePasso.Length;
        ultimoSomPasso = indice;

        var clip = sonsDePasso[indice];
        if (clip == null) return;

        fontePassos.pitch = pitchBasePasso + UnityEngine.Random.Range(-variacaoPitchPasso, variacaoPitchPasso);
        fontePassos.PlayOneShot(clip, volumePasso);
    }

    /// <summary>
    /// Desliza a peça (com um pulinho discreto) até a posição dos pés indicada.
    /// Usado quando dois jogadores dividem a casa e as peças se ajeitam lado a lado.
    /// </summary>
    public void DeslizarPara(Vector3 posicaoPes)
    {
        PararDeslize();
        rotinaDeslize = StartCoroutine(RotinaDeslizar(posicaoPes));
    }

    private IEnumerator RotinaDeslizar(Vector3 destino)
    {
        Vector3 inicio = PosicaoDosPes();

        if ((destino - inicio).sqrMagnitude > 0.00001f)
        {
            float duracao = Mathf.Max(0.05f, duracaoDeslize);
            for (float t = 0f; t < duracao; t += Time.deltaTime)
            {
                float p = t / duracao;
                AplicarPose(Vector3.Lerp(inicio, destino, Mathf.SmoothStep(0f, 1f, p)),
                    Mathf.Sin(p * Mathf.PI), FatorDoDeslize, 0f);
                yield return null;
            }
        }

        AplicarPose(destino, 0f, 0f, 0f);
        rotinaDeslize = null;
    }

    private void PararDeslize()
    {
        if (rotinaDeslize == null) return;

        StopCoroutine(rotinaDeslize);
        rotinaDeslize = null;
    }

    // ---------- Cambalhota (erro) ----------

    /// <summary>
    /// Lança a peça até a posição dos pés indicada, em uma cambalhota: ela sobe, cresce (vindo em
    /// direção à câmera) e gira, depois diminui e pousa em pé. Use com "yield return".
    /// </summary>
    public IEnumerator LancarPara(Vector3 destinoPes)
    {
        PararDeslize();

        Vector3 inicio = PosicaoDosPes();
        float duracao = Mathf.Max(0.2f, duracaoCambalhota);

        // Para trás: a peça gira no sentido em que o topo dela vai em direção ao lado de onde ela sai.
        float sentido = (destinoPes.x <= inicio.x) ? 1f : -1f;
        if (inverterCambalhota) sentido = -sentido;

        // Distância (no mundo) dos pés até o centro do corpo, na pose de repouso.
        Vector3 pesParaCentro = DeslocamentoDoCentro(rotacaoBase, escalaBase) - DeslocamentoDosPes(rotacaoBase, escalaBase);

        float alturaVoo = alturaCambalhota * FatorDistancia(inicio, destinoPes, 4f);
        float larguraSombra = PrepararSombraDoVoo();
        float deslocamentoY = transform.position.y - inicio.y;
        AplicarOrdemNoVoo(true);

        for (float t = 0f; t < duracao; t += Time.deltaTime)
        {
            float p = t / duracao;
            float arco = Mathf.Sin(p * Mathf.PI);

            Vector3 chao = Vector3.Lerp(inicio, destinoPes, Mathf.SmoothStep(0f, 1f, p));
            alturaCameraEmVoo = chao.y + deslocamentoY;
            Vector3 pes = chao
                          + eixoPulo.normalized * (arco * alturaVoo);

            float angulo = voltasNoAr * 360f * sentido * Mathf.SmoothStep(0f, 1f, p);
            float escala = Mathf.Lerp(1f, escalaMaximaNoVoo, arco); // cresce até o topo e diminui na descida

            AplicarPoseDeVoo(pes, pesParaCentro, angulo, escala);
            AtualizarSombraDoVoo(chao, larguraSombra, arco * alturaVoo);
            yield return null;
        }

        AplicarPoseDeVoo(destinoPes, pesParaCentro, 0f, 1f);
        alturaCameraEmVoo = null;
        AplicarOrdemNoVoo(false);

        yield return Assentar();
    }

    private void OnDisable()
    {
        if (sombraDoVoo != null) sombraDoVoo.enabled = false;
    }

    private float PrepararSombraDoVoo()
    {
        if (sombraDoVoo == null)
        {
            const int lado = 64;
            texturaSombraDoVoo = new Texture2D(lado, lado, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[lado * lado];
            for (int y = 0; y < lado; y++)
            {
                for (int x = 0; x < lado; x++)
                {
                    float raio = new Vector2((x + 0.5f) * 2f / lado - 1f,
                        (y + 0.5f) * 2f / lado - 1f).magnitude;
                    byte alpha = (byte)Mathf.RoundToInt(255f * (1f - Mathf.SmoothStep(0f, 1f, raio)));
                    pixels[y * lado + x] = new Color32(255, 255, 255, alpha);
                }
            }
            texturaSombraDoVoo.SetPixels32(pixels);
            texturaSombraDoVoo.Apply(false, true);

            // A sombra fica no plano do tabuleiro enquanto a peça gira e muda de escala.
            var objetoSombra = new GameObject("Sombra do voo");
            sombraDoVoo = objetoSombra.AddComponent<SpriteRenderer>();
            sombraDoVoo.enabled = false;
            sombraDoVoo.sprite = Sprite.Create(texturaSombraDoVoo, new Rect(0f, 0f, lado, lado),
                new Vector2(0.5f, 0.5f), lado, 0, SpriteMeshType.FullRect);
        }

        float largura = 0f;
        var partes = renderersCorpo ?? GetComponentsInChildren<Renderer>();
        foreach (var parte in partes)
        {
            if (parte == null || !parte.enabled || !parte.gameObject.activeInHierarchy) continue;
            if (parte.bounds.size.x <= largura) continue;
            largura = parte.bounds.size.x;
            sombraDoVoo.sortingLayerID = parte.sortingLayerID;
            sombraDoVoo.sortingOrder = parte.sortingOrder - 1;
        }
        return largura > 0f ? largura : 0.6f;
    }

    private void AtualizarSombraDoVoo(Vector3 posicaoChao, float largura, float altura)
    {
        float distancia = Mathf.Clamp01(altura / 2f);
        float escala = largura * Mathf.Lerp(1.05f, 1.5f, distancia);
        sombraDoVoo.transform.position = posicaoChao;
        sombraDoVoo.transform.localScale = new Vector3(escala, escala * 0.42f, 1f);
        sombraDoVoo.color = new Color(0.04f, 0.025f, 0.08f, Mathf.Lerp(0.56f, 0.22f, distancia));
        sombraDoVoo.enabled = isActiveAndEnabled;
    }

    /// <summary>Pose do voo: o CENTRO do corpo segue o caminho; rotação e escala giram em torno dele.</summary>
    private void AplicarPoseDeVoo(Vector3 posPes, Vector3 pesParaCentro, float anguloGraus, float multiplicadorEscala)
    {
        Quaternion rotacao = Quaternion.AngleAxis(anguloGraus, eixoBalanco) * rotacaoBase;
        Vector3 escala = escalaBase * multiplicadorEscala;
        Vector3 centro = posPes + pesParaCentro;

        transform.SetPositionAndRotation(centro - DeslocamentoDoCentro(rotacao, escala), rotacao);
        transform.localScale = escala;
    }

    private Vector3 DeslocamentoDoCentro(Quaternion rotacao, Vector3 escalaLocal)
    {
        Vector3 escalaPai = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
        return rotacao * Vector3.Scale(centroLocal, Vector3.Scale(escalaLocal, escalaPai));
    }

    /// <summary>Durante o voo a peça passa por cima de tudo (ordem de desenho maior); depois volta ao normal.</summary>
    private void AplicarOrdemNoVoo(bool voando)
    {
        if (!voando && sombraDoVoo != null) sombraDoVoo.enabled = false;
        if (voando == ordemElevada) return;

        if (spritesDaPeca == null)
        {
            spritesDaPeca = GetComponentsInChildren<SpriteRenderer>(true);
            ordensOriginais = new int[spritesDaPeca.Length];
        }

        for (int i = 0; i < spritesDaPeca.Length; i++)
        {
            if (spritesDaPeca[i] == null) continue;

            if (voando)
            {
                ordensOriginais[i] = spritesDaPeca[i].sortingOrder;
                spritesDaPeca[i].sortingOrder += bonusOrdemNoVoo;
            }
            else
            {
                spritesDaPeca[i].sortingOrder = ordensOriginais[i];
            }
        }

        ordemElevada = voando;
    }

    /// <summary>Pequeno balanço que vai diminuindo depois que a peça para (peça "assentando").</summary>
    private IEnumerator Assentar()
    {
        const float duracao = 0.45f;
        Vector3 pes = PosicaoDosPes();

        for (float t = 0f; t < duracao; t += Time.deltaTime)
        {
            float balanco = Mathf.Sin(t * 16f) * anguloBalanco * 0.5f * Mathf.Exp(-7f * t);
            AplicarPose(pes, 0f, 0f, balanco);
            yield return null;
        }

        AplicarPose(pes, 0f, 0f, 0f);
    }
    // ---------- Comemoração (vitória) ----------

    /// <summary>Faz a peça pular sem parar no lugar, até IrParaInicio() ser chamado.</summary>
    public void ComecarComemoracao(float multiplicadorAltura = 1.6f)
    {
        PararComemoracao();
        PararDeslize();
        DefinirDestaque(false);
        rotinaComemoracao = StartCoroutine(RotinaComemorar(multiplicadorAltura));
    }

    public void PararComemoracao()
    {
        if (rotinaComemoracao == null) return;

        StopCoroutine(rotinaComemoracao);
        rotinaComemoracao = null;
    }

    private IEnumerator RotinaComemorar(float multiplicadorAltura)
    {
        Vector3 pes = PosicaoDosPes();
        float sinal = 1f;

        while (true)
        {
            float duracao = Mathf.Max(0.2f, duracaoPuloComemoracao);
            for (float t = 0f; t < duracao; t += Time.deltaTime)
            {
                float p = t / duracao;
                // Sin^0.8 deixa a subida e a descida mais suaves e o topo do pulo mais "flutuante".
                float arco = Mathf.Pow(Mathf.Sin(p * Mathf.PI), 0.8f);
                float balanco = Mathf.Sin(p * Mathf.PI * 2f) * arco * anguloBalanco * balancoComemoracao * sinal;

                AplicarPose(pes, arco, multiplicadorAltura, balanco);
                yield return null;
            }

            AplicarPose(pes, 0f, 0f, 0f);
            sinal = -sinal;

            if (pausaEntrePulosComemoracao > 0f)
                yield return new WaitForSeconds(pausaEntrePulosComemoracao);
        }
    }
    // ---------- Pintura ----------
    private void Pintar(Renderer[] renderers, Color cor)
    {
        if (renderers == null) return;

        foreach (var r in renderers)
        {
            if (r == null) continue;

            if (r is SpriteRenderer sprite)
            {
                sprite.color = cor;
                continue;
            }

            // Renderers 3D: MaterialPropertyBlock evita criar cópias de material.
            r.GetPropertyBlock(bloco);
            bloco.SetColor(IdCor, cor);        // Built-in / Unlit
            bloco.SetColor(IdBaseColor, cor);  // URP / HDRP
            r.SetPropertyBlock(bloco);
        }
    }

    // ---------- Ajuda no Editor ----------
    private void OnDrawGizmos()
    {
        if (pontoDosPes == null) return;

        // Marca o pivot dos pés na Scene View (cruz + círculo ciano).
        Gizmos.color = Color.cyan;
        Vector3 p = pontoDosPes.position;
        Gizmos.DrawWireSphere(p, tamanhoGizmo);
        Gizmos.DrawLine(p + Vector3.left * tamanhoGizmo * 2f, p + Vector3.right * tamanhoGizmo * 2f);
        Gizmos.DrawLine(p + Vector3.down * tamanhoGizmo * 2f, p + Vector3.up * tamanhoGizmo * 2f);
    }

#if UNITY_EDITOR
    [ContextMenu("Criar Ponto dos Pés na Base do Sprite")]
    private void CriarPontoDosPes()
    {
        var renderers = (renderersCorpo != null && renderersCorpo.Length > 0)
            ? renderersCorpo
            : GetComponentsInChildren<Renderer>();

        bool encontrou = false;
        Bounds limites = new Bounds();
        foreach (var r in renderers)
        {
            if (r == null) continue;

            if (!encontrou)
            {
                limites = r.bounds;
                encontrou = true;
            }
            else
            {
                limites.Encapsulate(r.bounds);
            }
        }

        if (!encontrou)
        {
            Debug.LogWarning("[PecaJogador] Nenhum renderer encontrado para calcular a base. Preencha 'Renderers Corpo' primeiro.", this);
            return;
        }

        Undo.RecordObject(this, "Criar ponto dos pés");

        if (pontoDosPes == null)
        {
            var objeto = new GameObject("PontoDosPes");
            Undo.RegisterCreatedObjectUndo(objeto, "Criar ponto dos pés");
            objeto.transform.SetParent(transform, false);
            pontoDosPes = objeto.transform;
        }

        // Centro da base do sprite. Depois é só arrastar o objeto na Scene View para afinar.
        pontoDosPes.position = new Vector3(limites.center.x, limites.min.y, limites.center.z);

        EditorUtility.SetDirty(this);
        Debug.Log("[PecaJogador] Ponto dos pés criado na base do corpo. Arraste-o na Scene View para ajustar.", this);
    }
#endif
}

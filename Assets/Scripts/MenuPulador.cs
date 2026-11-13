using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Faz peças pularem de tile em tile, para cima, enquanto o cenário desce (efeito esteira).
/// Coloque num objeto vazio, arraste os Tabuleiros em "segmentos" (mesma ordem de baixo p/ cima
/// do ScrollInfinitoTabuleiros) e as peças em "pecas". As peças NÃO devem ser filhas dos tabuleiros.
/// </summary>
public class MenuPulador : MonoBehaviour
{
    [System.Serializable]
    public class Pulador
    {
        public PecaJogador peca;
        [Tooltip("Tile inicial na lista geral (0 = primeiro tile do primeiro tabuleiro).")]
        public int tileInicial = 3;
        [Tooltip("Altura na tela (0 = embaixo, 1 = topo) abaixo da qual a peça pula para o próximo tile.")]
        [Range(0f, 1f)] public float alturaAlvo = 0.5f;
        [Tooltip("Deslocamento lateral para as peças não se sobreporem.")]
        public float deslocamentoX = 0f;

        [HideInInspector] public int tileAtual;
        [HideInInspector] public bool pulando;
        [HideInInspector] public float tempo;
        [HideInInspector] public float espera;
        [HideInInspector] public Vector3 offsetInicio; // pés relativos ao tile de origem
        [HideInInspector] public Quaternion rotacaoBase;
        [HideInInspector] public float sinal = 1f;
    }

    [SerializeField] private Transform[] segmentos;
    [SerializeField] private Pulador[] pecas;
    [SerializeField] private Camera cam;

    [Header("Pulo")]
    [SerializeField] private float duracaoPulo = 0.35f;
    [SerializeField] private float alturaPulo = 0.25f;
    [SerializeField] private float anguloBalanco = 12f;
    [Tooltip("Marque se o caminho de cada tabuleiro começa no topo (Casa 1 em cima).")]
    [SerializeField] private bool caminhoDeCimaParaBaixo = false;

    private readonly List<TileTabuleiro> tiles = new List<TileTabuleiro>();

    private void Start()
    {
        if (cam == null) cam = Camera.main;

        // Mesma ordem usada pelo scroll: de baixo para cima.
        System.Array.Sort(segmentos, (a, b) => a.position.y.CompareTo(b.position.y));

        foreach (var seg in segmentos)
        {
            var doSegmento = new List<TileTabuleiro>(seg.GetComponentsInChildren<TileTabuleiro>());
            if (caminhoDeCimaParaBaixo) doSegmento.Reverse();
            tiles.AddRange(doSegmento);
        }

        foreach (var p in pecas)
        {
            p.tileAtual = ((p.tileInicial % tiles.Count) + tiles.Count) % tiles.Count;
            p.rotacaoBase = p.peca.transform.rotation;
            p.espera = Random.Range(0f, 0.5f);
            ColocarNoTile(p);
        }
    }

    private void LateUpdate() // depois do scroll, para acompanhar o tile
    {
        foreach (var p in pecas)
        {
            if (p.pulando) Pular(p);
            else
            {
                ColocarNoTile(p);
                p.espera -= Time.deltaTime;
                if (p.espera <= 0f && AbaixoDaAltura(p)) Iniciar(p);
            }
        }
    }

    private Vector3 PouroDoTile(Pulador p, int indice) =>
        tiles[indice].PosicaoDePouso + Vector3.right * p.deslocamentoX;

    private void ColocarNoTile(Pulador p) =>
        PosicionarPes(p, PouroDoTile(p, p.tileAtual), 0f);

    private bool AbaixoDaAltura(Pulador p)
    {
        float y = cam.WorldToViewportPoint(p.peca.PosicaoDosPes()).y;
        return y < p.alturaAlvo;
    }

    private void Iniciar(Pulador p)
    {
        p.pulando = true;
        p.tempo = 0f;
        p.sinal = -p.sinal;
        p.offsetInicio = p.peca.PosicaoDosPes() - tiles[p.tileAtual].PosicaoDePouso;
    }

    private void Pular(Pulador p)
    {
        p.tempo += Time.deltaTime;
        float t = Mathf.Clamp01(p.tempo / duracaoPulo);
        int proximo = (p.tileAtual + 1) % tiles.Count;

        // Origem e destino são lidos ao vivo, então o pulo acompanha o cenário descendo.
        Vector3 inicio = tiles[p.tileAtual].PosicaoDePouso + p.offsetInicio;
        Vector3 fim = PouroDoTile(p, proximo);

        float arco = Mathf.Sin(t * Mathf.PI);
        float balanco = Mathf.Sin(t * Mathf.PI * 2f) * arco * anguloBalanco * p.sinal;

        PosicionarPes(p, Vector3.Lerp(inicio, fim, t) + Vector3.up * (arco * alturaPulo), balanco);

        if (t >= 1f)
        {
            p.tileAtual = proximo;
            p.pulando = false;
            p.espera = 0.05f;
        }
    }

    /// <summary>Gira a peça (em Z) e a move para que os PÉS fiquem em "pes".</summary>
    private void PosicionarPes(Pulador p, Vector3 pes, float graus)
    {
        var tr = p.peca.transform;
        tr.rotation = Quaternion.AngleAxis(graus, Vector3.forward) * p.rotacaoBase;
        tr.position += pes - p.peca.PosicaoDosPes();
    }
}
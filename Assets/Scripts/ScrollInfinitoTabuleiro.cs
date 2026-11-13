using UnityEngine;

/// <summary>
/// Faz os segmentos de tabuleiro descerem em loop infinito.
/// Coloque em um objeto vazio (ex.: o "Cenario") e arraste Tabuleiro (1), (2), (3) em "segmentos".
/// </summary>
public class ScrollInfinitoTabuleiros : MonoBehaviour
{
    [SerializeField] private Transform[] segmentos;
    [SerializeField] private float velocidade = 1.5f;
    [Tooltip("Folga extra abaixo da tela antes de reciclar o segmento.")]
    [SerializeField] private float margem = 1f;
    [SerializeField] private Camera cam;

    private float[] meiaAltura;   // meia altura de cada segmento (pelos renderers)
    private float[] offsetCentro; // distância do pivô ao centro visual
    private float tamanhoLoop;    // distância total do ciclo (espaçamento * qtd de segmentos)

    private void Awake()
    {
        if (cam == null) cam = Camera.main;

        // Garante a ordem de baixo para cima
        System.Array.Sort(segmentos, (a, b) => a.position.y.CompareTo(b.position.y));

        meiaAltura = new float[segmentos.Length];
        offsetCentro = new float[segmentos.Length];
        for (int i = 0; i < segmentos.Length; i++)
        {
            var renderers = segmentos[i].GetComponentsInChildren<Renderer>();
            Bounds b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            meiaAltura[i] = b.extents.y;
            offsetCentro[i] = b.center.y - segmentos[i].position.y;
        }

        // Espaçamento = distância entre o 1º e o 2º segmento como você montou no editor
        float espacamento = segmentos[1].position.y - segmentos[0].position.y;
        tamanhoLoop = espacamento * segmentos.Length;
    }

    private void Update()
    {
        float limiteInferior = cam.transform.position.y - cam.orthographicSize - margem;

        for (int i = 0; i < segmentos.Length; i++)
        {
            var seg = segmentos[i];
            seg.position += Vector3.down * velocidade * Time.deltaTime;

            float topoDoSegmento = seg.position.y + offsetCentro[i] + meiaAltura[i];
            if (topoDoSegmento < limiteInferior)
                seg.position += Vector3.up * tamanhoLoop;
        }
    }
}
using UnityEngine;
using UnityEngine.UI;

public partial class MenuPaginado : MonoBehaviour
{
    [Header("Botões de navegação")]
    [SerializeField] private Button botaoAnterior;   // MenuBtn (1)
    [SerializeField] private Button botaoProximo;    // MenuBtn (4)

    [Header("Objetos que ficam desativados")]
    [SerializeField] private GameObject[] objetosDesativados; // Voltar e Home, Guia, Config

    [Header("Páginas (pontos indicadores)")]
    [SerializeField] private Pagina[] paginas;

    [Header("Opções")]
    [SerializeField] private bool loop = true;
    [SerializeField] private int paginaInicial = 0;

    private int paginaAtual;

    [System.Serializable]
    public class Pagina
    {
        public GameObject normal;       // filho "Revanche"
        public GameObject selecionado;  // filho "Revanche (1)"
        public GameObject conteudo;     // (opcional) conteúdo exibido nessa página
    }

    private void Awake()
    {
        foreach (var obj in objetosDesativados)
            if (obj != null) obj.SetActive(false);

        if (botaoAnterior != null) botaoAnterior.onClick.AddListener(Anterior);
        if (botaoProximo != null) botaoProximo.onClick.AddListener(Proximo);
    }

    private void Start()
    {
        PrepararGlossario();
        IrParaPagina(paginaInicial);
    }

    private void OnDestroy()
    {
        RemoverEventosDoGlossario();
        if (botaoAnterior != null) botaoAnterior.onClick.RemoveListener(Anterior);
        if (botaoProximo != null) botaoProximo.onClick.RemoveListener(Proximo);
    }

    public void Proximo()
    {
        int novo = paginaAtual + 1;
        if (novo >= paginas.Length)
            novo = loop ? 0 : paginas.Length - 1;
        IrParaPagina(novo);
    }

    public void Anterior()
    {
        int novo = paginaAtual - 1;
        if (novo < 0)
            novo = loop ? paginas.Length - 1 : 0;
        IrParaPagina(novo);
    }

    public void IrParaPagina(int index)
    {
        FecharGlossario();
        if (paginas == null || paginas.Length == 0) return;
        paginaAtual = Mathf.Clamp(index, 0, paginas.Length - 1);

        for (int i = 0; i < paginas.Length; i++)
        {
            bool ativa = i == paginaAtual;
            var p = paginas[i];

            // Troca Revanche <-> Revanche (1)
            if (p.normal != null) p.normal.SetActive(!ativa);
            if (p.selecionado != null) p.selecionado.SetActive(ativa);

            if (p.conteudo != null) p.conteudo.SetActive(ativa);
        }
    }
}

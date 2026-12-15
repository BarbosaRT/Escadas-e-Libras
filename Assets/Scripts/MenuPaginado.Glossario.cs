using UnityEngine;
using UnityEngine.UI;

public partial class MenuPaginado
{
    [Header("Glossário do Guia")]
    [SerializeField] private Button livro;
    [SerializeField] private RectTransform glossario;
    [SerializeField] private Button voltarGlossario;

    private void PrepararGlossario()
    {
        if (livro != null && glossario != null)
            livro.onClick.AddListener(AbrirGlossario);
        if (voltarGlossario != null)
            voltarGlossario.onClick.AddListener(FecharGlossario);
    }

    private void RemoverEventosDoGlossario()
    {
        if (livro != null) livro.onClick.RemoveListener(AbrirGlossario);
        if (voltarGlossario != null) voltarGlossario.onClick.RemoveListener(FecharGlossario);
    }

    private void OnDisable() => FecharGlossario();

    private void AbrirGlossario()
    {
        if (glossario == null) return;
        glossario.gameObject.SetActive(true);
    }

    private void FecharGlossario()
    {
        if (glossario != null) glossario.gameObject.SetActive(false);
    }
}

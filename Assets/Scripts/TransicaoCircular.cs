using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>Mantém a peça em primeiro plano desde a decolagem até o encaixe na seleção.</summary>
public class TransicaoCircular : MonoBehaviour
{
    private Material iris;
    private Canvas canvas;

    public void Iniciar(Animator animador, Material material, Color cor, TransicaoJogar menu,
        float preparacao, float giro, Vector2 pouso, float cobrir, float revelar)
    {
        DontDestroyOnLoad(gameObject);
        var peca = animador != null ? animador.GetComponent<Image>() : null;
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue;
        if (peca != null) canvas.scaleFactor = peca.canvas.rootCanvas.scaleFactor;
        gameObject.AddComponent<GraphicRaycaster>();

        // A imagem transparente já bloqueia um segundo toque durante a preparação.
        var fundo = NovaImagem("Íris");
        fundo.rectTransform.anchorMin = Vector2.zero;
        fundo.rectTransform.anchorMax = Vector2.one;
        fundo.rectTransform.sizeDelta = Vector2.zero;
        fundo.color = cor;
        iris = new Material(material);
        fundo.material = iris;
        iris.SetFloat("_Radius", 0f);
        iris.SetFloat("_Fill", 1f);

        StartCoroutine(Animar(animador, peca, menu, preparacao, giro, pouso, cobrir, revelar));
    }

    private Image NovaImagem(string nome)
    {
        var imagem = new GameObject(nome, typeof(Image)).GetComponent<Image>();
        imagem.rectTransform.SetParent(transform, false);
        return imagem;
    }

    private IEnumerator Animar(Animator animador, Image peca, TransicaoJogar menu, float preparacao,
        float giro, Vector2 pouso, float cobrir, float revelar)
    {
        Scene origem = menu.gameObject.scene;
        while (!menu.Pronta) yield return null;
        menu.IniciarPulo();
        yield return new WaitForSecondsRealtime(preparacao);

        // O clipe anima a preparação. A partir do giro, usamos coordenadas do Canvas
        // para que as âncoras do menu não desloquem o pouso em telas mais altas.
        Vector2 inicio = default, tamanho = default;
        if (peca != null)
        {
            animador.enabled = false;
            var rt = peca.rectTransform;
            inicio = (Vector2)rt.localPosition;
            tamanho = rt.rect.size;
            rt.SetParent(transform, false);
            rt.anchorMin = rt.anchorMax = Vector2.one * 0.5f;
            peca.raycastTarget = false;
        }

        var eventos = EventSystem.current;
        if (eventos != null && eventos.gameObject.scene == origem)
            eventos.gameObject.SetActive(false);

        float raio = ConfigurarIris(pouso);
        float duracao = Mathf.Max(giro, cobrir);
        for (float t = 0f; ; t += Time.unscaledDeltaTime)
        {
            float abertura = Mathf.InverseLerp(duracao - cobrir, duracao, t);
            iris.SetFloat("_Radius", raio * abertura * abertura * (2f - abertura));
            if (peca != null)
                Girar(peca.rectTransform, inicio, tamanho, pouso, Mathf.Clamp01(t / giro));
            if (t >= duracao) break;
            yield return null;
        }

        menu.MostrarSelecao();
        // O primeiro quadro da seleção ainda está coberto. Projete as partes
        // no quadro seguinte, com a câmera pronta, já avançando a abertura.
        yield return null;

        var selecao = FindAnyObjectByType<SelecaoPersonagens>();
        Parte cabeca = null, corpo = null;
        if (peca != null && selecao != null && selecao.Cabeca != null && selecao.Corpo != null)
        {
            cabeca = new Parte(this, peca, selecao.Cabeca);
            corpo = new Parte(this, peca, selecao.Corpo);
            peca.enabled = false;
        }

        iris.SetFloat("_Fill", 0f);
        for (float t = Time.unscaledDeltaTime; t < revelar; t += Time.unscaledDeltaTime)
        {
            float p = t / revelar;
            iris.SetFloat("_Radius", raio * p * (1f + p - p * p));
            float ajuste = Mathf.SmoothStep(0f, 1f, p / 0.5f);
            cabeca?.Ajustar(ajuste);
            corpo?.Ajustar(ajuste);
            if (cabeca == null && peca != null) peca.canvasRenderer.SetAlpha(1f - ajuste);
            yield return null;
        }

        cabeca?.Concluir();
        corpo?.Concluir();
        SceneManager.UnloadSceneAsync(origem);
        Destroy(gameObject);
    }

    private float ConfigurarIris(Vector2 pouso)
    {
        Vector2 tela = new Vector2(Screen.width, Screen.height);
        Vector2 centro = Vector2.one * 0.5f + pouso * canvas.scaleFactor / tela;
        float aspecto = tela.x / tela.y;
        iris.SetVector("_Center", new Vector4(centro.x, centro.y, 0f, 0f));
        iris.SetFloat("_Aspect", aspecto);
        Vector2 canto = Vector2.Max(centro, Vector2.one - centro);
        canto.x *= aspecto;
        return canto.magnitude + 0.025f;
    }

    private static void Girar(RectTransform rt, Vector2 inicio, Vector2 tamanho, Vector2 pouso, float t)
    {
        float progresso = Mathf.SmoothStep(0f, 1f, t);
        Vector2 centro = Vector2.Lerp(inicio, pouso, progresso);
        centro.y += 220f * Mathf.Sin(Mathf.PI * progresso);
        rt.localRotation = Quaternion.Euler(0f, 0f, -360f * progresso);
        rt.anchoredPosition = centro;
        // Comprime levemente a base no contato. O encaixe nas imagens reais
        // da seleção completa a recuperação sem um quadro de espera.
        float contato = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.88f, 1f, t));
        rt.sizeDelta = Vector2.Lerp(tamanho, new Vector2(154f, 530f), progresso)
            + new Vector2(5f, -18f) * contato;
        rt.anchoredPosition -= Vector2.up * (9f * contato);
    }

    // Os sprites individuais e a peça inteira foram recortados da mesma arte.
    // Os retângulos dos recortes permitem trocar as imagens sem mudar a silhueta.
    private sealed class Parte
    {
        private readonly Image original, copia;
        private readonly Vector2 inicio, tamanho, destino, tamanhoFinal;
        private readonly Color corInicial;

        public Parte(TransicaoCircular transicao, Image peca, Image alvo)
        {
            original = alvo;
            copia = transicao.NovaImagem(alvo.name);
            copia.sprite = alvo.sprite;
            copia.raycastTarget = false;
            corInicial = peca.color;
            Rect baseSprite = peca.sprite.rect;
            Rect recorte = alvo.sprite.rect;
            Vector2 escala = peca.rectTransform.rect.size / baseSprite.size;
            inicio = peca.rectTransform.anchoredPosition + (recorte.center - baseSprite.center) * escala;
            tamanho = recorte.size * escala;

            var raiz = alvo.canvas.rootCanvas;
            Camera camera = raiz.renderMode == RenderMode.ScreenSpaceOverlay ? null : raiz.worldCamera;
            RectTransform rt = alvo.rectTransform;
            Vector2 Projetar(Vector2 ponto)
            {
                Vector2 pixel = RectTransformUtility.WorldToScreenPoint(camera, rt.TransformPoint(ponto));
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    (RectTransform)transicao.transform, pixel, null, out Vector2 local);
                return local;
            }

            destino = Projetar(rt.rect.center);
            tamanhoFinal = Projetar(rt.rect.max) - Projetar(rt.rect.min);
            original.enabled = false;
            Ajustar(0f);
        }

        public void Ajustar(float t)
        {
            copia.rectTransform.anchoredPosition = Vector2.Lerp(inicio, destino, t);
            copia.rectTransform.sizeDelta = Vector2.Lerp(tamanho, tamanhoFinal, t);
            copia.color = Color.Lerp(corInicial, original.color, t);
        }

        public void Concluir() => original.enabled = true;
    }

    private void OnDestroy()
    {
        if (iris != null) Destroy(iris);
    }
}

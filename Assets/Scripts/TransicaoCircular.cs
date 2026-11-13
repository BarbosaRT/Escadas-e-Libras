using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 1) O verde abre a partir do centro e cobre a tela, com a peça por cima.
/// 2) Espera o pulo terminar e carrega a cena por baixo.
/// 3) Um buraco abre no verde (a peça some junto) e revela a cena nova.
/// Sobrevive à troca de cena (DontDestroyOnLoad).
/// </summary>
public class TransicaoCircular : MonoBehaviour
{
    public void Iniciar(RectTransform personagem, Material material, Color cor, string cena,
    float cobrir, float revelar, float sumir, bool centrar,
    float instanteDeCarregar, float instanteDoFade)
    {
        DontDestroyOnLoad(gameObject);
        StartCoroutine(Rotina(personagem, material, cor, cena, cobrir, revelar, sumir, centrar,
            instanteDeCarregar, instanteDoFade));
    }

    private IEnumerator Rotina(RectTransform personagem, Material material, Color cor, string cena,
        float cobrir, float revelar, float sumir, bool centrar,
        float instanteDeCarregar, float instanteDoFade)
    {
        // ---------- Centro da íris (calculado antes de mover a peça) ----------
        Vector2 centro = new Vector2(0.5f, 0.5f);
        Canvas origem = personagem != null ? personagem.GetComponentInParent<Canvas>().rootCanvas : null;

        if (centrar && personagem != null)
        {
            Camera camOrigem = origem.renderMode == RenderMode.ScreenSpaceOverlay ? null : origem.worldCamera;
            Vector3 mundo = personagem.TransformPoint(personagem.rect.center);
            Vector2 tela = RectTransformUtility.WorldToScreenPoint(camOrigem, mundo);
            centro = new Vector2(tela.x / Screen.width, tela.y / Screen.height);
        }

        // ---------- Canvas persistente, acima de tudo ----------
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = short.MaxValue - 1;

        var escalaOrigem = origem != null ? origem.GetComponent<CanvasScaler>() : null;
        if (escalaOrigem != null)
        {
            var escala = gameObject.AddComponent<CanvasScaler>();
            escala.uiScaleMode = escalaOrigem.uiScaleMode;
            escala.referenceResolution = escalaOrigem.referenceResolution;
            escala.screenMatchMode = escalaOrigem.screenMatchMode;
            escala.matchWidthOrHeight = escalaOrigem.matchWidthOrHeight;
            escala.referencePixelsPerUnit = escalaOrigem.referencePixelsPerUnit;
            escala.scaleFactor = escalaOrigem.scaleFactor;
        }

        gameObject.AddComponent<GraphicRaycaster>(); // bloqueia cliques durante a transição

        // ---------- Verde (criado primeiro, fica ABAIXO da peça) ----------
        var objetoIris = new GameObject("Iris", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var rtIris = (RectTransform)objetoIris.transform;
        rtIris.SetParent(transform, false);
        rtIris.anchorMin = Vector2.zero;
        rtIris.anchorMax = Vector2.one;
        rtIris.offsetMin = Vector2.zero;
        rtIris.offsetMax = Vector2.zero;

        var iris = objetoIris.GetComponent<Image>();
        iris.color = cor;
        iris.material = new Material(material);
        iris.raycastTarget = true;
        Material mat = iris.material;

        float aspecto = (float)Screen.width / Screen.height;
        float dx = Mathf.Max(centro.x, 1f - centro.x) * aspecto;
        float dy = Mathf.Max(centro.y, 1f - centro.y);
        float raioMax = Mathf.Sqrt(dx * dx + dy * dy) * 1.05f;

        mat.SetVector("_Center", new Vector4(centro.x, centro.y, 0f, 0f));
        mat.SetFloat("_Aspect", aspecto);
        mat.SetFloat("_Fill", 1f);   // modo preenchimento: verde DENTRO do raio
        mat.SetFloat("_Radius", 0f); // começa sem nada visível

        // ---------- A peça passa a viver neste canvas, por cima do verde ----------
        CanvasGroup grupo = null;
        if (personagem != null)
        {
            personagem.SetParent(transform, true); // o Animator continua tocando
            personagem.SetAsLastSibling();

            // Canvas próprio, com ordem maior que a do verde: garante que fica por cima.
            var canvasPeca = personagem.GetComponent<Canvas>();
            if (canvasPeca == null) canvasPeca = personagem.gameObject.AddComponent<Canvas>();
            canvasPeca.overrideSorting = true;
            canvasPeca.sortingOrder = short.MaxValue; // mesmo canvas raiz, mas a peça passa à frente
            personagem.gameObject.AddComponent<GraphicRaycaster>().enabled = false;

            grupo = personagem.GetComponent<CanvasGroup>();
            if (grupo == null) grupo = personagem.gameObject.AddComponent<CanvasGroup>();
            grupo.blocksRaycasts = false;
        }

        // ---------- 1) O verde abre e cobre a tela ----------
        for (float t = 0f; t < cobrir; t += Time.unscaledDeltaTime)
        {
            float p = Mathf.SmoothStep(0f, 1f, t / cobrir);
            mat.SetFloat("_Radius", Mathf.Lerp(0f, raioMax, p));
            yield return null;
        }
        mat.SetFloat("_Radius", raioMax);

        // ---------- 2) Espera o momento de carregar e carrega a cena por baixo ----------
        // (o verde já cobriu a tela, então a troca fica escondida)
        // O fade da peça é controlado por relógio próprio, então pode começar já durante a espera.
        while (Time.unscaledTime < instanteDeCarregar)
        {
            AtualizarFade(grupo, instanteDoFade, sumir);
            yield return null;
        }

        AsyncOperation carregamento = SceneManager.LoadSceneAsync(cena);
        while (!carregamento.isDone)
        {
            AtualizarFade(grupo, instanteDoFade, sumir);
            yield return null;
        }

        yield return null; // frames para o Start() da cena nova rodar por baixo
        yield return null;

        // ---------- 3) Um buraco abre no verde e revela a cena nova ----------
        mat.SetFloat("_Fill", 0f);   // modo buraco: transparente DENTRO do raio
        mat.SetFloat("_Radius", 0f); // tela continua toda verde, sem emenda visível

        for (float t = 0f; t < revelar; t += Time.unscaledDeltaTime)
        {
            float p = Mathf.SmoothStep(0f, 1f, t / revelar);
            mat.SetFloat("_Radius", Mathf.Lerp(0f, raioMax, p));

            // Sem tempo máximo definido, a peça some junto com o início da revelação.
            if (float.IsPositiveInfinity(instanteDoFade) && grupo != null && sumir > 0f)
                grupo.alpha = 1f - Mathf.Clamp01(t / sumir);
            else
                AtualizarFade(grupo, instanteDoFade, sumir);

            yield return null;
        }

        Destroy(mat);
        Destroy(gameObject); // leva junto o canvas, o verde e a peça
    }

    /// <summary>Faz a peça sumir a partir de "instanteDoFade", mesmo com a animação ainda tocando.</summary>
    private static void AtualizarFade(CanvasGroup grupo, float instanteDoFade, float duracao)
    {
        if (grupo == null || float.IsPositiveInfinity(instanteDoFade)) return;

        float decorrido = Time.unscaledTime - instanteDoFade;
        if (decorrido < 0f) return;

        grupo.alpha = duracao > 0f ? 1f - Mathf.Clamp01(decorrido / duracao) : 0f;
    }

}
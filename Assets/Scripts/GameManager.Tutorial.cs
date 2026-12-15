using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public partial class GameManager
{
    const string ChaveTutorial = "EscadasLibras.Tutorial.v1";
    public bool TutorialAtivo => guia != null;
    Canvas guia;
    Vector3 posicaoInicialCamera;
    CameraFollow seguindo;
    Image mao, sinal, resposta, cartao, avancar;
    Image[] pontos;
    enum LicaoTutorial { Erro, Acerto, Trampolim }
    LicaoTutorial licao;
    bool continuar, pular, abrirTutorialSolicitado;
    int segundoGiro, terceiroGiro, retorno;
    int DestinoTutorial => roleta.NumeroTutorial - (licao == LicaoTutorial.Erro ? 1 : 0);

    void PrepararTutorial(bool manual = false)
    {
        if (TutorialAtivo || !tabuleiro || !botaoConfirmar
            || (!manual && PlayerPrefs.GetInt(ChaveTutorial) != 0)) return;

        licao = LicaoTutorial.Erro;
        continuar = pular = false;
        seguindo = null;

        // Sequência reproduzível, sem alterar o gerador aleatório da partida.
        uint seed = 20261215;
        int Bit()
        {
            seed = unchecked(1664525u * seed + 1013904223u);
            return (int)(seed >> 31);
        }
        roleta.NumeroTutorial = 3 + Bit();
        segundoGiro = 3 + Bit();
        retorno = 1 + Bit();
        terceiroGiro = 3 + Bit();

        posicaoInicialCamera = Camera.main.transform.position;
        guia = new GameObject("Tutorial", typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster)).GetComponent<Canvas>();
        guia.renderMode = RenderMode.ScreenSpaceOverlay;
        guia.sortingOrder = 500;
        var escala = guia.GetComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(540, 960);
        escala.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        var sair = Icone("TutorialPular", guia.transform, "errado", 54, 0, -55);
        sair.rectTransform.anchorMin = sair.rectTransform.anchorMax = new Vector2(.5f, 1);
        BotaoTutorial(sair, () =>
        {
            pular = true;
            sair.gameObject.SetActive(false);
            if (Estado != EstadoPartida.MovendoPeca) EncerrarTutorial();
        });
        cartao = Icone("Associacao", guia.transform, "Panel_UI", 100, 0, 0);
        cartao.rectTransform.anchorMin = cartao.rectTransform.anchorMax = new Vector2(.5f, .8f);
        cartao.rectTransform.sizeDelta = new Vector2(264, 100);
        cartao.preserveAspect = false;
        sinal = Icone("Sinal", cartao.transform, null, 70, -82, 0);
        resposta = Icone("Resposta", cartao.transform, "errado", 52, 84, 0);
        pontos = new Image[4];
        for (int i = 0; i < pontos.Length; i++)
        {
            pontos[i] = Icone("Ponto", cartao.transform, null, 17, (i % 2)*26 - 13, (i/2)*26 - 13);
            pontos[i].rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            pontos[i].color = new Color32(0, 69, 96, 255);
        }
        cartao.gameObject.SetActive(false);
        avancar = Icone("TutorialAvancar", guia.transform, "play_novo_v2", 76, 0, 85);
        avancar.rectTransform.anchorMin = avancar.rectTransform.anchorMax = new Vector2(.5f, 0);
        avancar.rectTransform.anchoredPosition = new Vector2(0, 85);
        BotaoTutorial(avancar, () => continuar = true);
        avancar.gameObject.SetActive(false);
        mao = Icone("Gesto", guia.transform, "cursor", 72, 0, 0);
    }

    static Image Icone(string nome, Transform pai, string recurso, float tamanho, float x, float y)
    {
        var img = new GameObject(nome, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(pai, false);
        img.rectTransform.sizeDelta = Vector2.one * tamanho;
        img.rectTransform.anchoredPosition = new Vector2(x,y);
        img.raycastTarget = false;
        img.preserveAspect = true;
        if (recurso != null) img.sprite = Resources.Load<Sprite>("Sprites/" + recurso);
        return img;
    }

    static void BotaoTutorial(Image img, UnityEngine.Events.UnityAction acao)
    {
        img.raycastTarget = true;
        var botao = img.gameObject.AddComponent<Button>();
        botao.targetGraphic = img;
        botao.onClick.AddListener(acao);
    }

    void LateUpdate()
    {
        if (!TutorialAtivo)
        {
            if (Keyboard.current?.tKey.wasPressedThisFrame == true)
                abrirTutorialSolicitado = true;
            if (!abrirTutorialSolicitado || Time.timeScale == 0 || TransicaoCircular.EmCurso
                || (Estado != EstadoPartida.AguardandoGiro && Estado != EstadoPartida.AguardandoJogada
                    && Estado != EstadoPartida.FimDeJogo))
                return;

            abrirTutorialSolicitado = false;
            PrepararTutorial(manual: true);
            if (!TutorialAtivo) return;
            ReiniciarPartida();
        }
        bool giro = Estado == EstadoPartida.AguardandoGiro;
        bool escolha = Estado == EstadoPartida.AguardandoJogada && tabuleiro.SelecaoAtiva;
        mao.enabled = giro || escolha;
        if (!mao.enabled) return;
        var canvas = botaoConfirmar.GetComponentInParent<Canvas>(true).rootCanvas;
        var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        float t = Time.unscaledTime;
        Vector2 alvo;
        if (giro)
            alvo = RectTransformUtility.WorldToScreenPoint(cam, roleta.GuiaTutorial(3.6f - Mathf.Repeat(t,1.6f)));
        else if (PodeConfirmar())
            alvo = RectTransformUtility.WorldToScreenPoint(cam, botaoConfirmar.transform.position);
        else
            alvo = tabuleiro.CentroTutorial(JogadorAtual.casaAtual + DestinoTutorial);
        mao.transform.position = alvo + new Vector2(27, -30) * guia.scaleFactor * (1 + .22f * Mathf.Sin(t*6));
    }

    IEnumerator EsperarAvanco()
    {
        continuar = false;
        avancar.gameObject.SetActive(true);
        while (!continuar) yield return null;
        avancar.gameObject.SetActive(false);
    }

    void MostrarPontos(int quantidade)
    {
        for (int i = 0; i < pontos.Length; i++)
        {
            pontos[i].enabled = i < quantidade;
            pontos[i].rectTransform.anchoredPosition = quantidade == 4
                ? new Vector2((i % 2)*26 - 13, (i/2)*26 - 13)
                : new Vector2((i - (quantidade - 1)*.5f)*24, 0);
        }
    }

    IEnumerator MostrarSinalTutorial()
    {
        cartao.gameObject.SetActive(true);
        sinal.sprite = roleta.SpriteDoNumero(NumeroSorteado);
        resposta.enabled = false;
        MostrarPontos(NumeroSorteado);
        yield return EsperarAvanco();
        yield return painelRoleta.Esconder();
        resposta.enabled = licao != LicaoTutorial.Acerto;
        resposta.sprite = Resources.Load<Sprite>(licao == LicaoTutorial.Erro ? "Sprites/errado" : "Sprites/spring");
        MostrarPontos(DestinoTutorial);
        if (licao == LicaoTutorial.Trampolim)
            tabuleiro.TrampolimTutorial(JogadorAtual.casaAtual + DestinoTutorial, retorno);
        tabuleiro.IniciarSelecao(JogadorAtual);
        botaoConfirmar.gameObject.SetActive(true);
        botaoConfirmar.interactable = false;
    }

    IEnumerator EncerrarLicaoTutorial()
    {
        Estado = EstadoPartida.TrocandoTurno;
        if (pular)
        {
            EncerrarTutorial();
            yield break;
        }
        if (licao == LicaoTutorial.Acerto)
        {
            resposta.sprite = Resources.Load<Sprite>("Sprites/certo");
            resposta.enabled = true;
        }
        else if (licao == LicaoTutorial.Trampolim)
        {
            sinal.sprite = Resources.Load<Sprite>("Sprites/spring");
            resposta.enabled = false;
            MostrarPontos(retorno);
        }
        yield return EsperarAvanco();
        cartao.gameObject.SetActive(false);
        if (licao != LicaoTutorial.Trampolim)
        {
            licao = licao == LicaoTutorial.Erro ? LicaoTutorial.Acerto : LicaoTutorial.Trampolim;
            roleta.NumeroTutorial = licao == LicaoTutorial.Acerto ? segundoGiro : terceiroGiro;
            yield return RotinaIniciarTurno();
            yield break;
        }
        var estrela = Icone("Chegada", guia.transform, "estrela", 148, 0, 160);
        var camera = Camera.main;
        seguindo = camera.GetComponent<CameraFollow>();
        if (seguindo) seguindo.enabled = false;
        var inicio = camera.transform.position;
        var fim = inicio + Vector3.up * ((tabuleiro.CentroTutorial(tabuleiro.CasaFinal).y / Screen.height - .5f)
            * 2 * camera.orthographicSize);
        for (float t = 0; t < 1; t += Time.deltaTime / 2.4f)
        {
            camera.transform.position = Vector3.Lerp(inicio, fim, Mathf.SmoothStep(0,1,t));
            estrela.transform.localScale = Vector3.one * Mathf.SmoothStep(0,1,t);
            yield return null;
        }
        yield return EsperarAvanco();
        EncerrarTutorial();
    }

    void EncerrarTutorial()
    {
        if (!TutorialAtivo) return;
        PlayerPrefs.SetInt(ChaveTutorial, 1);
        PlayerPrefs.Save();
        Destroy(guia.gameObject);
        guia = null;
        roleta.NumeroTutorial = -1;
        Camera.main.transform.position = posicaoInicialCamera;
        if (seguindo) seguindo.enabled = true;
        ReiniciarPartida();
    }
}

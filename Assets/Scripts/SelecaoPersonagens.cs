using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tela de seleção de personagens: duas etapas (Jogador 1 e Jogador 2) na mesma cena.
/// Cada jogador escolhe nome, aparência e cor; as duas cores nunca se repetem (se o jogador escolhe a
/// cor que o outro está usando, os dois trocam). O botão Jogar grava a configuração e carrega a partida.
/// </summary>
public class SelecaoPersonagens : MonoBehaviour
{
    [Serializable]
    public class OpcaoCor
    {
        [Tooltip("Cor que esta bolinha representa (enum do jogo).")]
        public CorJogador cor;
        [Tooltip("Botão da bolinha. A cor visual é lida da Image dele.")]
        public Button botao;
    }

    [Header("Elementos da tela")]
    [SerializeField] private TMP_InputField campoNome;
    [SerializeField] private OpcaoCor[] opcoes;

    [Header("Navegação")]
    [Tooltip("Seta da direita: vai do Jogador 1 para o Jogador 2.")]
    [SerializeField] private Button botaoProximo;
    [Tooltip("Seta da esquerda: volta do Jogador 2 para o Jogador 1.")]
    [SerializeField] private Button botaoAnterior;
    [SerializeField] private Button botaoJogar;
    [Tooltip("Botão voltar (canto superior esquerdo).")]
    [SerializeField] private Button botaoVoltar;

    [Header("Cenas")]
    [SerializeField] private string cenaDoJogo = "Game";
    [Tooltip("Cena para onde o botão voltar leva na etapa do Jogador 1 (menu inicial).")]
    [SerializeField] private string cenaDoMenu = "Inicio";

    [Header("Visual")]
    [SerializeField] private float escalaCorSelecionada = 1.25f;
    [SerializeField] private int limiteCaracteresNome = 12;

    [SerializeField] private CatalogoPersonagens catalogo;
    [SerializeField] private Image[] corpos, acessorios;
    [SerializeField] private Image cabeca;
    [SerializeField] private Button[] coresAcessorio, miniaturas;
    [SerializeField] private RectTransform[] posicoes;
    [SerializeField] private RectTransform corpoEsquerda, corpoDireita;
    [SerializeField] private Button[] miniaturasCorpo;

    private readonly Aparencia[] visuais = {
        new Aparencia { corAcessorio = CorJogador.Amarelo },
        new Aparencia { corAcessorio = CorJogador.Azul }
    };

    private int etapa; // 0 = Jogador 1, 1 = Jogador 2
    private readonly string[] nomes = { "", "" };
    private readonly int[] corEscolhida = { 0, 1 }; // índice em "opcoes" de cada jogador

    internal Image Cabeca => cabeca;
    internal Image Corpo => corpos[visuais[etapa].corpo];

    private void Awake()
    {
        if (campoNome != null)
        {
            campoNome.characterLimit = limiteCaracteresNome;
            campoNome.onValueChanged.AddListener(texto => nomes[etapa] = texto);
        }

        for (int i = 0; i < opcoes.Length; i++)
        {
            int indice = i;
            opcoes[i].botao.onClick.AddListener(() => EscolherCor(indice));
            coresAcessorio[i].onClick.AddListener(() =>
            {
                visuais[etapa].corAcessorio = opcoes[indice].cor;
                AtualizarCores();
            });
        }
        for (int i = 0; i < miniaturas.Length; i++)
        {
            int indice = i;
            miniaturas[i].onClick.AddListener(() => SelecionarAcessorio(indice));
        }
        for (int i = 0; i < miniaturasCorpo.Length; i++)
        {
            int indice = i;
            miniaturasCorpo[i].onClick.AddListener(() =>
            {
                visuais[etapa].corpo = indice;
                AtualizarVisual();
            });
        }


        if (botaoProximo != null) botaoProximo.onClick.AddListener(() => MostrarEtapa(1));
        if (botaoAnterior != null) botaoAnterior.onClick.AddListener(() => MostrarEtapa(0));
        if (botaoJogar != null) botaoJogar.onClick.AddListener(Jogar);
        if (botaoVoltar != null) botaoVoltar.onClick.AddListener(Voltar);
    }

    // ---------- Etapas ----------
    private void MostrarEtapa(int novaEtapa)
    {
        etapa = novaEtapa;

        if (campoNome != null)
        {
            // SetTextWithoutNotify: não dispara onValueChanged e não sobrescreve o nome do outro jogador.
            campoNome.SetTextWithoutNotify(nomes[etapa]);
            if (campoNome.placeholder is TMP_Text placeholder) placeholder.text = "Jogador " + (etapa + 1);
        }

        if (botaoProximo != null) botaoProximo.gameObject.SetActive(etapa == 0);
        if (botaoAnterior != null) botaoAnterior.gameObject.SetActive(etapa == 1);
        if (botaoJogar != null) botaoJogar.gameObject.SetActive(etapa == 1);

        AtualizarCores();
    }

    // ---------- Cores ----------
    private void EscolherCor(int indice)
    {
        int outro = 1 - etapa;

        // Se o outro jogador já usa essa cor, os dois trocam (assim nunca ficam iguais).
        if (corEscolhida[outro] == indice) corEscolhida[outro] = corEscolhida[etapa];
        corEscolhida[etapa] = indice;

        AtualizarCores();
    }

    private void AtualizarCores()
    {
        int atual = corEscolhida[etapa];

        for (int i = 0; i < opcoes.Length; i++)
        {
            if (opcoes[i].botao == null) continue;
            bool selecionado = visuais[etapa].corAcessorio == opcoes[i].cor;
            coresAcessorio[i].transform.localScale = Vector3.one * (selecionado ? escalaCorSelecionada : 1f);
            opcoes[i].botao.transform.localScale = Vector3.one * (i == atual ? escalaCorSelecionada : 1f);
        }

        AtualizarVisual();
    }

    private void SelecionarAcessorio(int indice)
    {
        visuais[etapa].acessorio = (indice + miniaturas.Length) % miniaturas.Length;
        AtualizarVisual();
    }

    private void AtualizarVisual()
    {
        var visual = visuais[etapa];
        var cor = opcoes[corEscolhida[etapa]].cor.ToColor();
        cabeca.color = cor;
        for (int i = 0; i < corpos.Length; i++)
        {
            corpos[i].enabled = i == visual.corpo;
            corpos[i].color = cor;
        }
        var corAcessorio = visual.corAcessorio.ToColor();
        foreach (var parte in acessorios)
        {
            parte.enabled = parte.transform.parent.GetSiblingIndex() == visual.acessorio;
            parte.color = corAcessorio;
        }
        int anterior = (visual.corpo + miniaturasCorpo.Length - 1) % miniaturasCorpo.Length;
        int seguinte = (visual.corpo + 1) % miniaturasCorpo.Length;
        for (int i = 0; i < miniaturasCorpo.Length; i++)
        {
            var item = miniaturasCorpo[i];
            item.transform.Find("Ícone").GetComponent<Image>().color = cor;
            item.gameObject.SetActive(i == anterior || i == seguinte);
            if (item.gameObject.activeSelf)
                ((RectTransform)item.transform).anchoredPosition =
                    (i == anterior ? corpoEsquerda : corpoDireita).anchoredPosition;
        }

        // Os encaixes e todas as miniaturas já estão na cena.
        for (int i = 0; i < miniaturas.Length; i++)
        {
            int lugar = (i - visual.acessorio + miniaturas.Length + posicoes.Length / 2) % miniaturas.Length;
            var item = miniaturas[i];
            foreach (Transform parte in item.transform)
                if (parte.TryGetComponent<Image>(out var icone)) icone.color = corAcessorio;
            bool lateral = lugar < posicoes.Length && lugar != posicoes.Length / 2;
            item.gameObject.SetActive(lateral);
            if (!lateral) continue;
            var retangulo = (RectTransform)item.transform;
            retangulo.anchoredPosition = posicoes[lugar].anchoredPosition;
            retangulo.localScale = posicoes[lugar].localScale;
        }
    }

    // ---------- Saída da tela ----------
    private void Jogar()
    {
        ConfigJogador Montar(int i)
        {
            string nome = nomes[i] == null ? "" : nomes[i].Trim();
            if (string.IsNullOrEmpty(nome)) nome = "Jogador " + (i + 1);
            return new ConfigJogador(nome, opcoes[corEscolhida[i]].cor, visuais[i]);
        }

        if (TransicaoCircular.EmCurso) return;
        ConfiguracaoPartida.Definir(Montar(0), Montar(1));

        TransicaoCircular.Carregar(cenaDoJogo);
    }

    private void Voltar()
    {
        if (etapa == 1) MostrarEtapa(0);
        else TransicaoCircular.Carregar(cenaDoMenu);
    }
}
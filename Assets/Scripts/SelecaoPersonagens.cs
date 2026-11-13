using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Tela de seleção de personagens: duas etapas (Jogador 1 e Jogador 2) na mesma cena.
/// Cada jogador escolhe nome e cor; as duas cores nunca se repetem (se o jogador escolhe a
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
    [SerializeField] private Image imagemPeca;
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
    [SerializeField] private string cenaDoMenu = "Menu";

    [Header("Visual")]
    [SerializeField] private float escalaCorSelecionada = 1.25f;
    [SerializeField] private int limiteCaracteresNome = 12;

    private int etapa; // 0 = Jogador 1, 1 = Jogador 2
    private readonly string[] nomes = { "", "" };
    private readonly int[] corEscolhida = { 0, 1 }; // índice em "opcoes" de cada jogador

    private void Awake()
    {
        if (campoNome != null)
        {
            campoNome.characterLimit = limiteCaracteresNome;
            campoNome.onValueChanged.AddListener(texto => nomes[etapa] = texto);
        }

        for (int i = 0; i < opcoes.Length; i++)
        {
            int indice = i; // captura para o lambda
            if (opcoes[i].botao != null) opcoes[i].botao.onClick.AddListener(() => EscolherCor(indice));
        }

        if (botaoProximo != null) botaoProximo.onClick.AddListener(() => MostrarEtapa(1));
        if (botaoAnterior != null) botaoAnterior.onClick.AddListener(() => MostrarEtapa(0));
        if (botaoJogar != null) botaoJogar.onClick.AddListener(Jogar);
        if (botaoVoltar != null) botaoVoltar.onClick.AddListener(Voltar);
    }

    private void Start()
    {
        if (opcoes.Length < 2)
            Debug.LogError("[SelecaoPersonagens] São necessárias pelo menos 2 cores.", this);

        MostrarEtapa(0);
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
            opcoes[i].botao.transform.localScale = Vector3.one * (i == atual ? escalaCorSelecionada : 1f);
        }

        // A peça de pré-visualização recebe a cor da bolinha escolhida.
        // A peça de pré-visualização usa a MESMA cor que a peça terá no jogo.
        if (imagemPeca != null)
            imagemPeca.color = opcoes[atual].cor.ToColor();
    }

    // ---------- Saída da tela ----------
    private void Jogar()
    {
        ConfigJogador Montar(int i)
        {
            string nome = nomes[i] == null ? "" : nomes[i].Trim();
            if (string.IsNullOrEmpty(nome)) nome = "Jogador " + (i + 1);
            return new ConfigJogador(nome, opcoes[corEscolhida[i]].cor);
        }

        ConfiguracaoPartida.Definir(Montar(0), Montar(1));

        SceneManager.LoadScene(cenaDoJogo);
    }

    private void Voltar()
    {
        if (etapa == 1) MostrarEtapa(0);
        else SceneManager.LoadScene(cenaDoMenu);
    }
}
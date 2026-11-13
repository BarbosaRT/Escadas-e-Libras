using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Mola (trampolim de erro, GDD 2.7.2). Fica no prefab da mola, que o Tabuleiro cria sob a peça
/// quando o jogador erra a quantidade de casas.
///
/// - Toca a animação do Animator (o estado padrão, ou o que você indicar abaixo).
/// - Avisa o momento em que a mola lança a peça (ponto da animação ajustável).
/// - Dura o tempo da animação: o Tabuleiro destrói a mola quando ela termina.
/// </summary>
public class MolaErro : MonoBehaviour
{
    [Header("Animação")]
    [Tooltip("Animator da mola. Vazio = procura neste objeto e nos filhos.")]
    [SerializeField] private Animator animator;
    [Tooltip("Nome do estado a tocar. Vazio = usa o estado padrão do Animator (o que toca sozinho ao criar o objeto).")]
    [SerializeField] private string estadoDaAnimacao = "";
    [Tooltip("Nome de um parâmetro Trigger que inicia a animação, se o seu Animator usar um. Vazio = não usa.")]
    [SerializeField] private string triggerDaAnimacao = "";

    [Header("Lançamento")]
    [Tooltip("Em que ponto da animação (0 = começo, 1 = fim) a mola lança a peça. Ajuste para casar com o momento em que a mola se solta.")]
    [SerializeField, Range(0f, 1f)] private float momentoDoLancamento = 0.45f;
    [Tooltip("Duração usada caso não seja possível ler o tamanho da animação (ex.: estado sem clip).")]
    [SerializeField] private float duracaoReserva = 0.6f;

    private void Reset()
    {
        animator = GetComponentInChildren<Animator>();
    }

    /// <summary>
    /// Toca a animação, chama "aoLancar" no momento do lançamento e termina quando a animação acaba.
    /// Use com "yield return".
    /// </summary>
    public IEnumerator Tocar(Action aoLancar)
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();

        if (animator != null)
        {
            if (!string.IsNullOrEmpty(triggerDaAnimacao)) animator.SetTrigger(triggerDaAnimacao);
            else if (!string.IsNullOrEmpty(estadoDaAnimacao)) animator.Play(estadoDaAnimacao, 0, 0f);
        }

        yield return null; // dá um frame para o Animator entrar no estado

        float duracao = LerDuracaoDaAnimacao();
        float instanteDoLancamento = duracao * momentoDoLancamento;
        bool lancou = false;

        for (float t = 0f; t < duracao; t += Time.deltaTime)
        {
            if (!lancou && t >= instanteDoLancamento)
            {
                lancou = true;
                aoLancar?.Invoke();
            }
            yield return null;
        }

        if (!lancou) aoLancar?.Invoke();
    }

    private float LerDuracaoDaAnimacao()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return duracaoReserva;

        AnimatorStateInfo info = animator.IsInTransition(0)
            ? animator.GetNextAnimatorStateInfo(0)
            : animator.GetCurrentAnimatorStateInfo(0);

        float velocidade = Mathf.Abs(info.speed * animator.speed);
        if (info.length <= 0.01f || velocidade < 0.01f) return duracaoReserva;

        float duracao = info.length / velocidade;
        return float.IsInfinity(duracao) || float.IsNaN(duracao) ? duracaoReserva : duracao;
    }
}
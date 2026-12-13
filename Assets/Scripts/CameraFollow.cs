using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [Header("Configurações")]
    [SerializeField] private float suavidade = 3f;
    [Tooltip("Suavidade quando a câmera segue o indicador de casa (contagem do erro). Maior = acompanha mais rápido.")]
    [SerializeField] private float suavidadeIndicador = 6f;

    [Header("Limites do movimento Y")]
    [SerializeField] private float limiteMinimoY = 0f;
    [SerializeField] private float limiteMaximoY = 5f;

    [Header("Offset Y")]
    [SerializeField] private float offset = 0f;
    [Tooltip("Offset Y usado só quando a câmera segue o indicador de casa (contagem do erro).")]
    [SerializeField] private float offsetIndicador = 0f;
    [Tooltip("Offset Y usado só enquanto a peça é lançada para trás pela mola.")]
    [SerializeField] private float offsetLancamento = 0f;

    private float posicaoInicialY;
    private float posicaoInicialX;
    private float posicaoInicialZ;

    private Jogador jogadorLancado;

    private void Start()
    {
        posicaoInicialX = transform.position.x;
        posicaoInicialY = transform.position.y;
        posicaoInicialZ = transform.position.z;
    }

    private void LateUpdate()
    {
        if (GameManager.Instance == null) return;

        // Identifica automaticamente o jogador da vez
        Jogador jogador = GameManager.Instance.JogadorAtual;

        if (jogador == null || jogador.peca == null) return;

        // Durante a contagem do erro, a câmera segue o indicador; fora dela, a peça do jogador da vez.
        Transform indicador = Tabuleiro.IndicadorAtivo;
        bool seguindoIndicador = indicador != null;
        // Mantem o enquadramento entre molas e durante a pausa antes da troca.
        if (jogadorLancado != jogador || GameManager.Instance.Estado == EstadoPartida.Preparando)
            jogadorLancado = null;
        if (Tabuleiro.PecaSendoLancada)
            jogadorLancado = jogador;

        float alvoY = seguindoIndicador ? indicador.position.y + offsetIndicador
            : jogadorLancado != null ? jogador.peca.AlturaCamera + offsetLancamento
            : jogador.peca.transform.position.y + offset;
        // Aplica os limites
        alvoY = Mathf.Clamp(
            alvoY,
            posicaoInicialY + limiteMinimoY,
            posicaoInicialY + limiteMaximoY
        );

        // Movimento suave
        float novaY = Mathf.Lerp(
            transform.position.y,
            alvoY,
            (seguindoIndicador ? suavidadeIndicador : suavidade) * Time.deltaTime
        );

        // Altera somente o eixo Y
        transform.position = new Vector3(
            posicaoInicialX,
            novaY,
            posicaoInicialZ
        );
    }
}
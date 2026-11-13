
using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [Header("Configurações")]
    [SerializeField] private float suavidade = 3f;

    [Header("Limites do movimento Y")]
    [SerializeField] private float limiteMinimoY = 0f;
    [SerializeField] private float limiteMaximoY = 5f;

    [Header("Offset Y")]
    [SerializeField] private float offset = 0f;

    private float posicaoInicialY;
    private float posicaoInicialX;
    private float posicaoInicialZ;

    private Transform personagemAtual;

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

        personagemAtual = jogador.peca.transform;

        // Posição desejada no eixo Y
        float alvoY = personagemAtual.position.y + offset;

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
            suavidade * Time.deltaTime
        );

        // Altera somente o eixo Y
        transform.position = new Vector3(
            posicaoInicialX,
            novaY,
            posicaoInicialZ
        );
    }
}

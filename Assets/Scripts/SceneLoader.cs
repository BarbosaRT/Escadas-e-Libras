using UnityEngine;

public class SceneLoader : MonoBehaviour
{
    public void LoadScene(string sceneName)
    {
        var partida = GameManager.Instance;
        if (partida != null && partida.gameObject.scene.name == sceneName
            && partida.Estado == EstadoPartida.FimDeJogo)
        {
            TransicaoCircular.Executar(partida.ReiniciarPartida);
            return;
        }

        TransicaoCircular.Carregar(sceneName);
    }
}

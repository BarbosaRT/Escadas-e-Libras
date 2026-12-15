using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct Aparencia
{
    public int corpo, acessorio;
    public CorJogador corAcessorio;
}

public class CatalogoPersonagens : ScriptableObject
{
    [Serializable]
    public class Opcao
    {
        public string nome;
        public Sprite[] partes;
        public float basePes;
    }

    public Opcao[] corpos, acessorios;

    // Todos os recortes estão no espaço da mesma prancheta, com origem embaixo.
    public IEnumerable<(Sprite sprite, Vector2 centro, Color cor, bool acessorio)> Montar(Aparencia visual, Color corCorpo)
    {
        var corpo = corpos[visual.corpo];
        var origem = new Vector2(540, corpo.basePes);
        foreach (var parte in corpo.partes)
            yield return (parte, parte.rect.center - origem, corCorpo, false);
        foreach (var parte in acessorios[visual.acessorio].partes)
            yield return (parte, parte.rect.center - origem, visual.corAcessorio.ToColor(), true);
    }
}

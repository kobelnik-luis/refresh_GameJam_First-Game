using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Etiqueta com o nome do que está embaixo do mouse (semente, vaso, fóssil...).
// Não precisa montar nada na cena: o script cria a própria tela e ela vale para o jogo todo.
// Uso em qualquer script:  Tooltip.Mostrar("Vaso");  Tooltip.Esconder();
// Para um objeto qualquer, use o componente NomeHover (escreve o nome no Inspector).
public class Tooltip : MonoBehaviour
{
    static Tooltip instancia;

    RectTransform caixa;
    TextMeshProUGUI texto;
    Canvas canvas;
    object dono; // quem pediu para mostrar (só ele esconde)

    static readonly Vector2 Distancia = new Vector2(18f, -18f); // da ponta do mouse até a etiqueta
    const float Margem = 8f; // espaço interno em volta do texto

    static Tooltip Instancia
    {
        get
        {
            if (!instancia) Criar();
            return instancia;
        }
    }

    // Mostra o nome. "quem" é opcional: serve para só aquele objeto conseguir esconder depois.
    public static void Mostrar(string nome, object quem = null)
    {
        if (string.IsNullOrWhiteSpace(nome)) { Esconder(quem); return; }
        var t = Instancia;
        t.dono = quem;
        t.texto.text = nome.Trim();
        t.caixa.gameObject.SetActive(true);
        t.Seguir();
    }

    public static void Esconder(object quem = null)
    {
        if (!instancia) return;
        if (quem != null && instancia.dono != null && instancia.dono != quem) return; // outro já está mostrando
        instancia.dono = null;
        instancia.caixa.gameObject.SetActive(false);
    }

    static void Criar()
    {
        var go = new GameObject("Tooltip");
        DontDestroyOnLoad(go);
        instancia = go.AddComponent<Tooltip>();

        var c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 32000; // por cima de tudo
        instancia.canvas = c;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Fundo escuro
        var fundo = new GameObject("Caixa", typeof(RectTransform), typeof(Image));
        fundo.transform.SetParent(go.transform, false);
        var img = fundo.GetComponent<Image>();
        img.color = new Color(0.12f, 0.08f, 0.05f, 0.9f);
        img.raycastTarget = false;
        instancia.caixa = (RectTransform)fundo.transform;
        instancia.caixa.pivot = new Vector2(0f, 1f); // canto de cima à esquerda fica no mouse
        instancia.caixa.anchorMin = instancia.caixa.anchorMax = new Vector2(0.5f, 0.5f); // posição a partir do centro da tela

        // Ajusta o tamanho da caixa ao texto
        var layout = fundo.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset((int)(Margem * 1.5f), (int)(Margem * 1.5f), (int)Margem, (int)Margem);
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        var fitter = fundo.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var txt = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI));
        txt.transform.SetParent(fundo.transform, false);
        instancia.texto = txt.GetComponent<TextMeshProUGUI>();
        instancia.texto.fontSize = 26f;
        instancia.texto.color = Color.white;
        // O material da fonte padrão do projeto está com a cor quase preta, o que escurece o texto.
        // fontMaterial cria uma cópia só desta etiqueta: deixa ela branca sem mexer nos outros textos.
        instancia.texto.fontMaterial.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
        instancia.texto.raycastTarget = false;
        instancia.texto.textWrappingMode = TextWrappingModes.NoWrap;

        fundo.SetActive(false);
        SceneManager.sceneLoaded += (_, __) => Esconder(); // trocou de cena: some
    }

    void LateUpdate()
    {
        if (caixa.gameObject.activeSelf) Seguir();
    }

    // Acompanha o mouse sem sair da tela
    void Seguir()
    {
        var area = (RectTransform)canvas.transform;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(area, Input.mousePosition, null, out Vector2 p);
        p += Distancia;

        Vector2 tam = caixa.rect.size;
        Rect r = area.rect;
        if (p.x + tam.x > r.xMax) p.x = r.xMax - tam.x;              // passou da direita
        if (p.y - tam.y < r.yMin) p.y += tam.y - Distancia.y * 2f;   // passou de baixo: vai para cima do mouse
        p.x = Mathf.Max(p.x, r.xMin);
        p.y = Mathf.Min(p.y, r.yMax);
        caixa.anchoredPosition = p;
    }
}

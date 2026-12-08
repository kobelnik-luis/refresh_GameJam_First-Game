using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Contorno (Outline) ao passar o mouse.
// Se o objeto for um botão desativado (Interactable desligado, ex.: Luz +/- no vaso comum), não mostra o hover.
public class IMG_Hover_Geral : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private Outline outline;
    private Selectable botao; // opcional: Button do mesmo objeto
    private bool mouseEmCima;

    void Start()
    {
        outline = GetComponent<Outline>();
        botao = GetComponent<Selectable>();
        if (outline) outline.enabled = false;
    }

    bool Ativo => !botao || botao.IsInteractable();

    public void OnPointerEnter(PointerEventData eventData)
    {
        mouseEmCima = true;
        if (outline) outline.enabled = Ativo;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        mouseEmCima = false;
        if (outline) outline.enabled = false;
    }

    // O botão pode ser desativado com o mouse em cima (ex.: abriu outro vaso): tira o contorno na hora
    void Update()
    {
        if (outline && outline.enabled && (!mouseEmCima || !Ativo)) outline.enabled = false;
    }

    void OnDisable()
    {
        mouseEmCima = false;
        if (outline) outline.enabled = false;
    }
}

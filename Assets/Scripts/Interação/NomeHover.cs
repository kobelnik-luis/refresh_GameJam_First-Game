using UnityEngine;
using UnityEngine.EventSystems;

// Coloque em qualquer objeto para mostrar um nome quando o mouse passar em cima.
// Funciona em UI (Image/Button) e em objetos do mundo com Collider2D.
public class NomeHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] string nome = "Nome";

    public void OnPointerEnter(PointerEventData ev) => Tooltip.Mostrar(nome, this);
    public void OnPointerExit(PointerEventData ev) => Tooltip.Esconder(this);

    void OnMouseEnter() => Tooltip.Mostrar(nome, this);
    void OnMouseExit() => Tooltip.Esconder(this);
    void OnDisable() => Tooltip.Esconder(this);
}

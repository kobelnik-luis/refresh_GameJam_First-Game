using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Um slot: ícone + quantidade. O quadrado do slot já vem desenhado na arte da barra.
// Arrastar e soltar:
//   - soltar em outro slot  -> move / troca / junta pilhas
//   - soltar num Vaso (mundo) -> planta a semente (Vaso.Plantar)
//   - soltar em qualquer outro lugar -> o item volta para o slot
// Clique rápido (sem arrastar e sem segurar) numa planta adulta -> abre o painel do vaso.
public class InventorySlot : MonoBehaviour,
    IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler, IPointerClickHandler, IPointerDownHandler,
    IPointerEnterHandler, IPointerExitHandler
{
    // ---- Nome do item ao passar o mouse ----
    bool mouseEmCima;

    public void OnPointerEnter(PointerEventData ev)
    {
        mouseEmCima = true;
        MostrarNome();
    }

    public void OnPointerExit(PointerEventData ev)
    {
        mouseEmCima = false;
        Tooltip.Esconder(this);
    }

    void MostrarNome()
    {
        var e = Entrada;
        if (!mouseEmCima || e == null || !e.item || fantasma) { Tooltip.Esconder(this); return; }
        string nome = string.IsNullOrEmpty(e.item.nome) ? e.item.name : e.item.nome;
        if (e.item.ehFossil) nome = nome.Trim() + " (Arraste-me até o microscópio para me estudar)";
        Tooltip.Mostrar(nome, this);
    }

    [Tooltip("Distância (unidades do mundo) para um item Vaso encaixar num slot livre do jardim")]
    [SerializeField] float raioSlotVaso = 1.5f;
    [Tooltip("Segurou mais que isso (segundos) = não é clique (é para pegar/arrastar)")]
    [SerializeField] float tempoMaxClique = 0.3f;
    float inicioToque;
    [SerializeField] Inventario.Local local = Inventario.Local.Inventario; // de quem é este slot
    [SerializeField] Image icone;
    [SerializeField] TMP_Text qtd;
    [SerializeField, Range(0f, 1f)] float alphaDuranteArraste = 0.35f;

    [Header("Timer (só no frigorífico)")]
    [SerializeField] GameObject indicador; // objeto que agrupa o círculo (some com o slot vazio)
    [SerializeField] Image circulo;        // a parte que vai se fechando
    [SerializeField] GameObject concluido; // opcional: aparece quando completa (ex.: o ✔)
    [Tooltip("Cor do círculo enquanto vai se preenchendo (semente ficando pronta)")]
    [SerializeField] Color corCirculoEnchendo = new Color(1f, 0.85f, 0.2f, 1f); // amarelo
    [SerializeField] Color corCirculoPronto = new Color(0.3f, 0.85f, 0.3f, 1f); // círculo completo = verde
    [Tooltip("Quão rápido o círculo alcança o progresso real (anima ao abrir/colocar a semente)")]
    [SerializeField] float velocidadeCirculo = 3f;

    [Header("Porta do frigorífico")]
    [Tooltip("Porta que abre/fecha a geladeira. Vazio = procura nos pais (o objeto Frigorífico).\n" +
             "Porta fechada: a semente e o círculo continuam aparecendo, mas o slot não pode ser usado.")]
    [SerializeField] IMGHover_Door_BackgroundRight porta;
    bool portaAberta = true;
    bool PortaFechada => local == Inventario.Local.Frigorifico && porta && !porta.estaAberta;

    [Header("Destaque (só no frigorífico): slot livre enquanto arrasta uma semente que pode entrar")]
    [SerializeField] Color corDestaque = new Color(0.45f, 1f, 0.45f, 0.45f);
    [Tooltip("Tamanho do círculo em relação ao slot (1 = do tamanho do slot)")]
    [SerializeField] float tamanhoDestaque = 1f;
    Image destaque;
    static ItemData itemArrastado; // semente sendo arrastada agora (null = nenhuma)
    static readonly System.Collections.Generic.List<InventorySlot> slotsFrigorifico =
        new System.Collections.Generic.List<InventorySlot>();

    static void DestacarFrigorifico(ItemData item)
    {
        itemArrastado = item;
        foreach (var s in slotsFrigorifico) if (s) s.AtualizarDestaque();
    }

    void AtualizarDestaque()
    {
        bool mostrar = itemArrastado && isActiveAndEnabled && !PortaFechada && !TemItem && PodeReceber(itemArrastado);
        if (mostrar && !destaque) CriarDestaque();
        if (destaque) destaque.gameObject.SetActive(mostrar);
    }

    // Círculo colorido atrás do ícone, centralizado no slot
    void CriarDestaque()
    {
        var go = new GameObject("Destaque", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(transform, false);
        rt.SetAsFirstSibling(); // atrás do ícone
        float lado = Mathf.Min(((RectTransform)transform).rect.width, ((RectTransform)transform).rect.height) * tamanhoDestaque;
        rt.sizeDelta = new Vector2(lado, lado);
        destaque = go.GetComponent<Image>();
        destaque.sprite = Vaso_Holder.Circulo();
        destaque.color = corDestaque;
        destaque.raycastTarget = false;
    }

    // -1 = automático: usa a ordem do slot entre os irmãos (1º slot = 0, 2º = 1...)
    [SerializeField] int indice = -1;
    public int Indice { get => indice; set => indice = value; }

    RectTransform fantasma; // cópia do ícone que segue o mouse
    Canvas canvas;

    void Awake()
    {
        canvas = GetComponentInParent<Canvas>().rootCanvas;

        icone.preserveAspect = true;
        icone.raycastTarget = true; // dá para pegar a semente clicando em qualquer parte do ícone

        // Índice automático pela posição visual: esquerda -> direita, cima -> baixo
        if (indice < 0 && transform.parent)
        {
            var ordem = System.Linq.Enumerable.ToList(transform.parent.GetComponentsInChildren<InventorySlot>(true));
            ordem.Sort((a, b) =>
            {
                Vector3 pa = a.transform.localPosition, pb = b.transform.localPosition;
                int x = pa.x.CompareTo(pb.x);
                return Mathf.Abs(pa.x - pb.x) > 1f ? x : pb.y.CompareTo(pa.y);
            });
            indice = ordem.IndexOf(this);
        }

        // O slot precisa de um Graphic para receber o drop mesmo vazio (ícone desligado).
        if (!TryGetComponent<Graphic>(out _))
            gameObject.AddComponent<Image>().color = Color.clear;

        if (qtd) qtd.raycastTarget = false;

        // Círculo que se fecha no sentido horário, começando no topo
        if (circulo)
        {
            circulo.type = Image.Type.Filled;
            circulo.fillMethod = Image.FillMethod.Radial360;
            circulo.fillOrigin = (int)Image.Origin360.Top;
            circulo.fillClockwise = true;
            circulo.raycastTarget = false;
        }

        if (local == Inventario.Local.Frigorifico && !porta)
            porta = GetComponentInParent<IMGHover_Door_BackgroundRight>();
    }

    // Porta fechada: a semente continua visível, mas o clique "atravessa" o slot
    // (vai para a porta, que abre a geladeira). Não dá para pegar, soltar nem ver o nome.
    void AplicarPorta()
    {
        portaAberta = !PortaFechada;
        icone.raycastTarget = portaAberta;
        if (TryGetComponent(out Graphic g)) g.raycastTarget = portaAberta;
        if (!portaAberta) { mouseEmCima = false; Tooltip.Esconder(this); }
        AtualizarDestaque();
    }

    bool mostrandoPos;

    void Update()
    {
        if (local != Inventario.Local.Frigorifico) return;

        // Pisca suave enquanto destacado
        if (destaque && destaque.gameObject.activeSelf)
        {
            var c = corDestaque;
            c.a *= 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 6f);
            destaque.color = c;
        }

        if (PortaFechada == portaAberta) AplicarPorta(); // a porta abriu/fechou

        var e = Entrada;
        if (e == null) return;

        // Círculo se preenche de amarelo, animado, até o progresso real; completo = verde
        if (circulo)
        {
            circulo.fillAmount = Mathf.MoveTowards(circulo.fillAmount, e.Progresso, velocidadeCirculo * Time.deltaTime);
            circulo.color = e.Pronta && circulo.fillAmount >= 0.999f ? corCirculoPronto : corCirculoEnchendo;
        }
        if (e.Pronta && e.item && e.item.viraNoFrigorifico) Inventario.Amadurecer(); // pré -> semente de verdade
        if (e.Pronta != mostrandoPos) Atualizar(); // completou -> troca para o sprite "pós"
    }

    Inventario.Entrada Entrada
    {
        get
        {
            var dados = Inventario.De(local);
            return indice >= 0 && indice < dados.Count ? dados[indice] : null;
        }
    }

    // Cada slot se atualiza sozinho: vazio = invisível (só aparece a arte da barra)
    void OnEnable()
    {
        Inventario.Mudou += Atualizar;
        Atualizar();
        if (local == Inventario.Local.Frigorifico) { slotsFrigorifico.Add(this); AtualizarDestaque(); }
    }

    void OnDisable()
    {
        Inventario.Mudou -= Atualizar;
        mouseEmCima = false;
        Tooltip.Esconder(this);
        slotsFrigorifico.Remove(this);
        if (destaque) destaque.gameObject.SetActive(false);
    }

    void Atualizar()
    {
        var e = Entrada;
        bool noFrigorifico = local == Inventario.Local.Frigorifico;
        mostrandoPos = e != null && e.Pronta;

        if (e != null)
        {
            var sprite = e.item.icone;
            if (noFrigorifico && mostrandoPos && e.item.iconeFrigorificoPos) sprite = e.item.iconeFrigorificoPos;
            else if (noFrigorifico && e.item.iconeFrigorificoPre) sprite = e.item.iconeFrigorificoPre;
            Definir(sprite, e.qtd);
        }
        else Limpar();

        if (indicador) indicador.SetActive(noFrigorifico && e != null);
        if (circulo)
        {
            if (e == null) circulo.fillAmount = 0f; // semente nova começa vazia e o Update anima o preenchimento
            circulo.color = mostrandoPos && circulo.fillAmount >= 0.999f ? corCirculoPronto : corCirculoEnchendo;
        }
        if (concluido) concluido.SetActive(mostrandoPos);
        if (noFrigorifico) AplicarPorta();
        if (mouseEmCima) MostrarNome(); // o item mudou com o mouse em cima (ex.: semente pré ficou pronta)
    }

    public void Definir(Sprite sprite, int quantidade)
    {
        icone.sprite = sprite;
        icone.enabled = true;
        if (qtd) qtd.text = quantidade > 1 ? quantidade.ToString() : ""; // 1 item não mostra número
    }

    public void Limpar()
    {
        icone.sprite = null;
        icone.enabled = false;
        if (qtd) qtd.text = "";
    }

    // Item que está neste slot (null = vazio). Usado por quem recebe um item arrastado (doação, microscópio...)
    public ItemData ItemAtual => Entrada != null ? Entrada.item : null;

    // Usado pelo ímã do ColetarItem
    public RectTransform IconeRect => icone.rectTransform;
    public Inventario.Local Local => local;
    public bool PodeReceber(ItemData item) => Inventario.PodeAdicionarNoSlot(item, indice, local);
    public bool Visivel => isActiveAndEnabled && !PortaFechada &&
        transform.lossyScale.x > canvas.transform.lossyScale.x * 0.05f; // barra recolhida = escala ~0

    bool TemItem => indice >= 0 && indice < Inventario.De(local).Count && Inventario.De(local)[indice] != null;

    public void OnBeginDrag(PointerEventData ev)
    {
        if (!TemItem) { ev.pointerDrag = null; return; } // slot vazio não arrasta
        if (Inventario.Fixo(Entrada.item)) { ev.pointerDrag = null; return; } // lista de afazeres não arrasta
        Tooltip.Esconder(this); // arrastando: o nome some

        // Cria o fantasma no canvas raiz, por cima de tudo, sem bloquear raycasts
        var go = new GameObject("ItemArrastado", typeof(RectTransform), typeof(Image));
        fantasma = (RectTransform)go.transform;
        fantasma.SetParent(canvas.transform, false);
        fantasma.SetAsLastSibling();

        var img = go.GetComponent<Image>();
        img.sprite = icone.sprite;
        img.preserveAspect = icone.preserveAspect;
        img.raycastTarget = false;

        // Mesmo tamanho visual do ícone, mesmo com a barra escalada pela animação
        Vector3 esc = icone.rectTransform.lossyScale;
        Vector3 escCanvas = canvas.transform.lossyScale;
        fantasma.sizeDelta = Vector2.Scale(icone.rectTransform.rect.size,
                                           new Vector2(esc.x / escCanvas.x, esc.y / escCanvas.y));

        icone.canvasRenderer.SetAlpha(alphaDuranteArraste);
        Seguir(ev);

        // Arrastando um vaso novo: destaca os slots livres do jardim
        if (Entrada != null && Entrada.item && Entrada.item.ehVaso) Vaso_Holder.Destacar(true);

        // Arrastando do inventário uma semente que pode ir para a geladeira: destaca os slots livres dela
        if (local == Inventario.Local.Inventario && Inventario.PodeIrPraGeladeira(Entrada.item))
            DestacarFrigorifico(Entrada.item);
    }

    public void OnDrag(PointerEventData ev)
    {
        if (fantasma) Seguir(ev);
    }

    public void OnEndDrag(PointerEventData ev)
    {
        if (fantasma) Destroy(fantasma.gameObject);
        fantasma = null;
        icone.canvasRenderer.SetAlpha(1f);
        Vaso_Holder.Destacar(false); // soltou: tira o destaque dos slots
        DestacarFrigorifico(null);

        // Soltou fora da UI? Tenta entregar para algo no mundo (ex.: um vaso).
        if (ev.pointerCurrentRaycast.gameObject == null && TemItem)
            SoltarNoMundo(ev.position);
    }

    // Chamado no slot DESTINO quando outro slot é solto em cima dele
    public void OnDrop(PointerEventData ev)
    {
        if (ev.pointerDrag && ev.pointerDrag.TryGetComponent(out InventorySlot origem) && origem != this)
            Inventario.Mover(origem.local, origem.Indice, local, Indice, 1); // arrastar leva só 1 da pilha
    }

    public void OnPointerDown(PointerEventData ev) => inicioToque = Time.unscaledTime;

    // Também impede que clicar num slot "atravesse" e feche o frigorífico.
    // A Unity só chama o clique se NÃO houve arraste; aqui também ignoramos quando segurou demais.
    public void OnPointerClick(PointerEventData ev)
    {
        if (ev.button != PointerEventData.InputButton.Left || ev.dragging) return;
        if (Time.unscaledTime - inicioToque > tempoMaxClique) return; // pressionou/segurou: não abre

        var e = Entrada;
        if (e != null && e.item && e.item.ehListaAfazeres)
        {
            ListaAfazeres.Abrir(e.item.imagemLista);
            return;
        }
        if (e != null && e.item && e.item.EhPlantaColhida)
            PainelVaso.AbrirItem(e.item, indice, local);
    }

    void SoltarNoMundo(Vector2 telaPos)
    {
        var cam = Camera.main;
        if (!cam) return;

        Vector2 mundo = cam.ScreenToWorldPoint(telaPos);
        var item = Inventario.De(local)[Indice].item;

        // Item "Vaso": soltou perto de um slot livre do jardim -> cria um vaso novo ali
        if (item.ehVaso)
        {
            var slot = Vaso.SlotLivreMaisPerto(mundo, raioSlotVaso);
            if (slot && Vaso.CriarNoSlot(item.prefabVaso, slot))
                Inventario.RemoverDoSlot(Indice, 1, local);
            return;
        }

        // Semente: basta soltar perto do vaso (raioPlantio de cada vaso)
        var vaso = Vaso.MaisPerto(mundo);
        if (vaso == null) return;

        if (vaso.Plantar(item))
            Inventario.RemoverDoSlot(Indice, 1, local);
    }

    void Seguir(PointerEventData ev)
    {
        RectTransformUtility.ScreenPointToWorldPointInRectangle(
            (RectTransform)canvas.transform, ev.position, ev.pressEventCamera, out Vector3 pos);
        fantasma.position = pos;
    }
}

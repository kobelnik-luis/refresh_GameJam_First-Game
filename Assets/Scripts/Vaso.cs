using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Vaso : MonoBehaviour
{
    public int id; // diferente em cada vaso da cena
    public bool criadoPorBotao; // marque só no prefab que o botão instancia

    [Header("Plantio")]
    [SerializeField] SpriteRenderer plantaRenderer; // filho do vaso que mostra a planta (opcional)
    [SerializeField] float raioPlantio = 1f;        // soltar a semente até essa distância (unidades do mundo) planta
    [SerializeField, Range(0f, 1f)] float escurecer = 0.6f; // cor do vaso com semente (1 = igual, 0 = preto)
    [SerializeField] GameObject iconeSede; // filho do vaso com o ícone "sede" (aparece quando o dia avança)
    [SerializeField] GameObject iconeColetar; // filho do vaso com o ícone "coletar" (aparece na fase final)

    [Header("Planta em cima do vaso")]
    [Tooltip("Posição da Planta (filho do vaso), igual para todas as fases")]
    [SerializeField] Vector2 posicaoPlanta = new Vector2(0.3f, 4.2f);
    [Tooltip("Tamanho do desenho em cada fase (unidades do mundo, 1 = um quadrado da grade): Inicial, Broto, Crescendo, Final.\n" +
             "O desenho é ajustado para caber num quadrado desse tamanho, sem distorcer, qualquer que seja a imagem.")]
    [SerializeField] float[] tamanhoPorFase = { 0.5f, 1.0f, 2.0f, 2.3f };
    [Header("Água")]
    [Tooltip("Segundos regando para a água subir um degrau (0 -> 25 -> 50 -> 75 -> 100)")]
    [SerializeField] float delayEncher = 1f;
    [Tooltip("Quanto sobe a cada degrau (em %)")]
    [SerializeField] float passoAgua = 25f;
    [Tooltip("Quanto acima do medidor ainda é o ponto certo. Passou disso = encharcada (perde o bônus).\n" +
             "Ex.: precisa 25 -> certo de 25 a 50. Precisa 50 -> certo de 50 a 75.")]
    [SerializeField] float toleranciaAcima = 25f;

    [Header("Luz (vaso de upgrade)")]
    [Tooltip("Marque no prefab do vaso com luz: libera os botões + / - de Luz no painel")]
    [SerializeField] bool controleLuz;
    [Tooltip("Quanto cada clique em + / - muda a luz (em %)")]
    [SerializeField] float passoLuz = 25f;
    [Tooltip("Só no vaso com luz: a planta fica este tanto maior (1.5 = 50% maior)")]
    [SerializeField] float escalaPlantaLuz = 1.5f;
    [Tooltip("Só no vaso com luz: onde fica a base da planta, em relação à altura do vaso (0.5 = metade do vaso, 0 = fundo, 1 = topo)")]
    [SerializeField, Range(0f, 1f)] float basePlantaNoVasoLuz = 0.5f;
    [Tooltip("Só no vaso com luz: ajuste extra da altura em cada fase (Semente, Broto, Crescendo, Final), somado ao Base Planta No Vaso Luz.\n" +
             "Mesma medida: 0.1 = sobe 10% da altura do vaso, -0.1 = desce. Ex.: só a Final mais baixa = 0, 0, 0, -0.1")]
    [SerializeField] float[] ajusteBaseLuzPorFase = { 0f, 0f, 0f, 0f };

    [Header("Encaixe no slot")]
    [Tooltip("Deslocamento do vaso em relação ao centro do slot quando encaixado (unidades do mundo).\n" +
             "Y positivo = mais para cima. Vale só para este prefab: os outros vasos no mesmo slot não mudam.")]
    [SerializeField] Vector2 deslocamentoEncaixe = Vector2.zero;

    public bool ControleLuz => controleLuz;
    public float Luz { get; private set; } // 0 a 100%, regulada pelos botões do painel
    public bool LuzOk => controleLuz && Semente != null && Mathf.Abs(Luz - Semente.luzNecessaria) < 0.01f;

    // + (direcao 1) ou - (direcao -1): sobe/desce um degrau (0, 25, 50, 75, 100)
    public void AjustarLuz(int direcao)
    {
        if (!controleLuz || Semente == null) return;
        Luz = Mathf.Clamp(Luz + passoLuz * Mathf.Sign(direcao), 0f, 100f);
        AtualizarVisual(); // a cor do vaso com luz depende da luz também
    }

    public ItemData Semente { get; private set; }
    public int Fase { get; private set; }   // 0 = Semente, 1 = Broto, 2 = Crescendo, 3 = Final
    public float Agua { get; private set; } // 0 a 100%
    public float AguaNecessaria => Semente ? Semente.aguaNecessaria : 0f;
    public float AguaMaxIdeal => Mathf.Min(100f, AguaNecessaria + toleranciaAcima);

    // Pouca água = abaixo do medidor (sede). Muita água = acima do limite (encharcada).
    public bool AguaSuficiente => Semente != null && Agua >= AguaNecessaria;
    public bool Encharcada => Semente != null && Agua > AguaMaxIdeal + 0.01f;
    public bool AguaIdeal => AguaSuficiente && !Encharcada; // o ponto certo: ganha o bônus
    public bool Regado => AguaSuficiente;
    public bool ComSede => Semente != null && !AguaSuficiente && !Pronta;
    public bool Pronta => Semente != null && Fase >= ItemData.FaseFinal; // fase final

    // Requisitos cumpridos para o bônus de venda (+50% cada).
    // Água em todo vaso; Luz só no vaso com controle de luz. CO2 ainda não está desbloqueado.
    public int RequisitosCumpridos => (AguaIdeal ? 1 : 0) + (LuzOk ? 1 : 0);
    public int PrecoVenda => Semente ? Semente.PrecoVenda(RequisitosCumpridos, Fase) : 0;

    bool cresceuHoje; // a planta só avança uma fase por dia

    SpriteRenderer sr;
    Color corOriginal;

    const string CENA_ARRASTAR = "GMP_Scene_Top";
    const float Z_VASO = -1f; // à frente do holder, evita empate de clique

    static Dictionary<int, Vaso> instancias = new Dictionary<int, Vaso>();
    static readonly List<Vaso> todos = new List<Vaso>(); // todos os vasos vivos (para saber quem ocupa cada slot)

    bool isBeingHeld;
    Transform holderAtual; // holder em que o vaso está encaixado
    List<Transform> holdersPerto = new List<Transform>();

    // true durante CriarNoSlot: o vaso que está nascendo é novo (não é o vaso fixo da cena)
    static bool criandoPorCodigo;

    // Cria um vaso novo (ex.: comprado na loja) encaixado no slot. Retorna o vaso criado.
    public static Vaso CriarNoSlot(GameObject prefab, Transform slot)
    {
        if (!prefab || !slot || OcupanteDe(slot) != null) return null;

        criandoPorCodigo = true;
        GameObject go;
        try { go = Instantiate(prefab, slot.position, Quaternion.identity); }
        finally { criandoPorCodigo = false; }

        var v = go.GetComponent<Vaso>();
        if (!v) { Destroy(go); return null; }
        v.holderAtual = slot;
        v.SeguirHolder();
        return v;
    }

    public static bool SlotOcupado(Transform slot) => OcupanteDe(slot) != null;

    // Slot (Vaso_Holder) livre mais perto do ponto, dentro do raio. null = nenhum.
    public static Transform SlotLivreMaisPerto(Vector2 ponto, float raio)
    {
        Transform melhor = null;
        float menor = raio;
        foreach (var h in GameObject.FindGameObjectsWithTag("VasoHolder"))
        {
            if (!h.activeInHierarchy || OcupanteDe(h.transform) != null) continue;
            float d = Vector2.Distance(ponto, h.transform.position);
            if (d <= menor) { menor = d; melhor = h.transform; }
        }
        return melhor;
    }

    void Awake()
    {
        if (criandoPorCodigo) criadoPorBotao = true; // vaso novo: não conta como os vasos fixos da cena

        if (!criadoPorBotao)
        {
            if (instancias.TryGetValue(id, out Vaso existente) && existente != null && existente != this)
            {
                Destroy(gameObject);
                return;
            }

            instancias[id] = this;
        }

        todos.Add(this);

        sr = GetComponent<SpriteRenderer>();
        if (sr) corOriginal = sr.color;

        // Ícones sempre desenhados NA FRENTE da planta (com a mesma Order in Layer, a planta adulta podia cobri-los)
        ColocarNaFrente(iconeSede);
        ColocarNaFrente(iconeColetar);
        if (iconeSede) iconeSede.SetActive(false);
        if (iconeColetar) iconeColetar.SetActive(false);
        if (plantaRenderer) plantaRenderer.enabled = false; // vaso começa vazio
        GerenciadorTempo.AoNovoDia += AoNovoDia;

        // Vaso que já nasce na cena começa encaixado no slot livre mais próximo
        if (!criadoPorBotao)
            holderAtual = HolderMaisPertoNaCena();

        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += AoCarregarCena;
    }

    // Confere os ícones de novo quando o vaso já está pronto: vaso vazio nunca mostra sede nem coletar
    void Start() => AtualizarVisual();

    void ColocarNaFrente(GameObject icone)
    {
        if (!icone) return;
        int frente = (plantaRenderer ? plantaRenderer.sortingOrder : 2) + 1;
        foreach (var r in icone.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (plantaRenderer) r.sortingLayerID = plantaRenderer.sortingLayerID;
            if (r.sortingOrder < frente) r.sortingOrder = frente;
        }
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        GerenciadorTempo.AoNovoDia -= AoNovoDia;
        todos.Remove(this);

        if (!criadoPorBotao && instancias.TryGetValue(id, out Vaso atual) && atual == this)
            instancias.Remove(id);
    }

    void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        // Os vasos só aparecem na GMP_Scene_Top (nas outras cenas ficam escondidos, mas continuam vivos)
        gameObject.SetActive(cena.name == CENA_ARRASTAR);
    }

    Vector3 cliqueInicio;
    bool cliqueNaPlanta;

    void Update()
    {
        // Clique (sem arrastar) numa planta abre o painel do vaso
        if (Input.GetMouseButtonDown(0))
        {
            cliqueNaPlanta = Semente != null && !PainelVaso.Aberto && !MouseSobreUI() && MouseEmCima();
            cliqueInicio = Input.mousePosition;
        }
        if (Input.GetMouseButtonUp(0) && cliqueNaPlanta)
        {
            cliqueNaPlanta = false;
            if ((Input.mousePosition - cliqueInicio).sqrMagnitude < 10f * 10f) // não foi um arraste
                PainelVaso.Abrir(this);
        }
    }

    static bool MouseSobreUI() =>
        UnityEngine.EventSystems.EventSystem.current &&
        UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();

    bool MouseEmCima()
    {
        var cam = Camera.main;
        if (!cam) return false;
        Vector3 m = cam.ScreenToWorldPoint(Input.mousePosition);
        m.z = 0f;

        bool naPlanta = plantaRenderer && plantaRenderer.enabled && Contem(plantaRenderer.bounds, m);
        bool noVaso = sr && Contem(sr.bounds, m);
        return naPlanta || noVaso;
    }

    static bool Contem(Bounds b, Vector3 p) =>
        p.x >= b.min.x && p.x <= b.max.x && p.y >= b.min.y && p.y <= b.max.y;

    // "Manter na coleção": só com a planta pronta (fase final). A versão final dela vai para o
    // inventário (para ser usada depois) e o vaso fica vazio.
    public bool Colher()
    {
        if (!Pronta) return false;
        if (!Inventario.Adicionar(Semente.ItemColhido(ItemData.FaseFinal))) return false; // inventário cheio: não colhe

        Esvaziar();
        return true;
    }

    // Vende a planta em qualquer fase: preço proporcional ao tamanho + bônus. O vaso fica vazio.
    public int Vender()
    {
        if (Semente == null) return 0;
        int valor = PrecoVenda;
        Dinheiro.Ganhar(valor);
        Esvaziar();
        return valor;
    }

    void Esvaziar()
    {
        Semente = null;
        Fase = 0;
        Agua = 0f;
        Luz = 0f;
        AtualizarPlanta();
        AtualizarVisual(); // cor normal, sem ícones
    }

    void LateUpdate()
    {
        // Acompanha o holder quando não está sendo segurado
        if (!isBeingHeld && holderAtual != null)
            SeguirHolder();
    }

    void SeguirHolder()
    {
        Vector3 p = holderAtual.position;
        p.x += deslocamentoEncaixe.x;
        p.y += deslocamentoEncaixe.y;
        p.z = Z_VASO;
        transform.position = p;
    }

    bool PodeArrastar()
    {
        // O vaso fica na cena DontDestroyOnLoad, então usa a cena ativa
        return SceneManager.GetActiveScene().name == CENA_ARRASTAR;
    }

    // ---- Nome ao passar o mouse: "Vaso" / "Vaso com luz", ou o nome da planta se tiver uma ----
    public string NomeHover
    {
        get
        {
            string vaso = controleLuz ? "Vaso com luz" : "Vaso";
            if (Semente == null) return vaso;
            string planta = string.IsNullOrEmpty(Semente.nome) ? Semente.name : Semente.nome.Trim();
            string[] fases = { "semente", "broto", "crescendo", "adulta" };
            return $"{planta} ({fases[Mathf.Clamp(Fase, 0, fases.Length - 1)]})";
        }
    }

    void OnMouseEnter() { if (!isBeingHeld && !MouseSobreUI()) Tooltip.Mostrar(NomeHover, this); }
    void OnMouseOver()  { if (isBeingHeld || PainelVaso.Aberto) Tooltip.Esconder(this); }
    void OnMouseExit()  => Tooltip.Esconder(this);
    void OnDisable()    => Tooltip.Esconder(this);

    void OnMouseDown()
    {
        if (!PodeArrastar() || PainelVaso.Aberto) return;

        isBeingHeld = true;

        // Se ainda não tem holder registrado, usa o que está tocando agora
        if (holderAtual == null)
            holderAtual = HolderMaisPerto();
    }

    void OnMouseDrag()
    {
        if (!isBeingHeld) return;

        Vector3 pos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        pos.z = Z_VASO;
        transform.position = pos;
    }

    void OnMouseUp()
    {
        if (!isBeingHeld) return;

        isBeingHeld = false;
        Encaixar();
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("VasoHolder") && !holdersPerto.Contains(other.transform))
            holdersPerto.Add(other.transform);
    }

    void OnTriggerExit2D(Collider2D other)
    {
        holdersPerto.Remove(other.transform);
    }

    // Holder mais próximo entre os que o vaso está tocando
    Transform HolderMaisPerto()
    {
        Transform maisPerto = null;
        float menorDist = float.MaxValue;

        foreach (Transform h in holdersPerto)
        {
            if (h == null || !h.gameObject.activeInHierarchy) continue;

            float d = Vector2.Distance(transform.position, h.position);
            if (d < menorDist)
            {
                menorDist = d;
                maisPerto = h;
            }
        }

        return maisPerto;
    }

    // Vaso que está encaixado neste slot (null = slot livre)
    static Vaso OcupanteDe(Transform holder)
    {
        foreach (var v in todos)
            if (v != null && v.holderAtual == holder) return v;
        return null;
    }

    // Slot livre mais próximo entre todos os da cena (usado só no início)
    Transform HolderMaisPertoNaCena()
    {
        Transform maisPerto = null;
        float menorDist = float.MaxValue;

        foreach (GameObject h in GameObject.FindGameObjectsWithTag("VasoHolder"))
        {
            if (OcupanteDe(h.transform) != null) continue; // já tem vaso

            float d = Vector2.Distance(transform.position, h.transform.position);
            if (d < menorDist)
            {
                menorDist = d;
                maisPerto = h.transform;
            }
        }

        return maisPerto;
    }

    // Dia novo: a água zera e o jogador precisa regar de novo (aparece a sede).
    // No vaso com luz, a luz também volta para 0% e precisa ser ajustada de novo.
    void AoNovoDia()
    {
        if (Semente == null) return;

        cresceuHoje = false;
        Agua = 0f;
        if (controleLuz) Luz = 0f;
        AtualizarVisual();
    }

    // Tamanho só da parte desenhada do sprite (sem o espaço transparente em volta).
    // Usa a malha "Tight" que a Unity gera contornando o desenho.
    static Vector2 TamanhoDoDesenho(Sprite sprite)
    {
        var v = sprite.vertices;
        if (v == null || v.Length == 0) return sprite.bounds.size;

        Vector2 min = v[0], max = v[0];
        foreach (var p in v) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
        return max - min;
    }

    float tempoRegando;          // segundos acumulados para o próximo degrau
    int ultimoFrameRegando = -10;

    // Chamado TODO frame pelos regadores enquanto estão em cima da planta.
    // A cada "Delay Encher" segundos a água sobe um degrau (25%), até 100%.
    // É o jogador que precisa tirar o regador no ponto certo. Saiu de cima: o degrau em andamento recomeça.
    // Retorna true enquanto ainda pode entrar água (para o som tocar).
    // Ao chegar no necessário, a planta avança uma fase (no máximo uma por dia).
    public bool Regando(float dt)
    {
        if (Semente == null || Agua >= 100f || dt <= 0f) return false;

        if (Time.frameCount - ultimoFrameRegando > 1) tempoRegando = 0f; // não estava regando: recomeça
        ultimoFrameRegando = Time.frameCount;

        tempoRegando += dt;
        if (tempoRegando >= delayEncher)
        {
            tempoRegando = 0f;
            Agua = Mathf.Min(100f, Agua + passoAgua);
            if (AguaSuficiente) Crescer();
            AtualizarVisual();
        }
        return true;
    }

    void Crescer()
    {
        if (cresceuHoje || Pronta) return;
        cresceuHoje = true;
        Fase = Mathf.Min(Fase + 1, ItemData.FaseFinal);
        AtualizarPlanta();
    }

    // Água no nível = vaso escuro. Com sede = cor normal e ícone de sede.
    // Pronta (fase final) = ícone "coletar" no lugar da sede.
    // Vaso com luz: só muda de cor com água E luz certas (água no ponto, sem encharcar, e luz igual à necessária).
    void AtualizarVisual()
    {
        bool mudarCor = controleLuz ? AguaIdeal && LuzOk : AguaSuficiente;
        if (sr) sr.color = mudarCor
            ? new Color(corOriginal.r * escurecer, corOriginal.g * escurecer, corOriginal.b * escurecer, corOriginal.a)
            : corOriginal;
        if (iconeSede) iconeSede.SetActive(ComSede);
        if (iconeColetar) iconeColetar.SetActive(Pronta);
    }

    // Tamanho da planta numa fase (o mesmo padrão usado em cima do vaso no jardim)
    public float TamanhoNaFase(int fase) =>
        tamanhoPorFase != null && tamanhoPorFase.Length > 0
            ? tamanhoPorFase[Mathf.Clamp(fase, 0, tamanhoPorFase.Length - 1)] : 1f;

    public Sprite SpriteVaso => sr ? sr.sprite : null;
    public Sprite SpritePlanta => plantaRenderer && plantaRenderer.enabled ? plantaRenderer.sprite : null;

    void AtualizarPlanta()
    {
        if (!plantaRenderer) return;
        plantaRenderer.sprite = Semente ? Semente.SpriteDaFase(Fase) : null;
        plantaRenderer.enabled = Semente != null;

        // Mesma posição em todas as fases; tamanho padronizado conforme a fase
        var t = plantaRenderer.transform;
        t.localPosition = new Vector3(posicaoPlanta.x, posicaoPlanta.y, t.localPosition.z);
        if (plantaRenderer.sprite && tamanhoPorFase != null && tamanhoPorFase.Length > 0)
        {
            float alvo = tamanhoPorFase[Mathf.Clamp(Fase, 0, tamanhoPorFase.Length - 1)];
            if (controleLuz) alvo *= escalaPlantaLuz; // vaso com luz: planta maior
            Vector2 desenho = TamanhoDoDesenho(plantaRenderer.sprite);
            float maior = Mathf.Max(desenho.x, desenho.y);
            if (maior > 0f)
            {
                // Escala no mundo para o lado maior do desenho ter "alvo" unidades,
                // compensando a escala do vaso (pai), que não é igual em x e y
                float s = alvo / maior;
                Vector3 pai = t.parent ? t.parent.lossyScale : Vector3.one;
                t.localScale = new Vector3(s / Mathf.Abs(pai.x), s / Mathf.Abs(pai.y), 1f);
            }
            if (controleLuz) DescerPlantaNoVaso(t);
        }
    }

    // Vaso com luz: a base do desenho da planta desce até a metade da altura do desenho do vaso
    // e fica centralizada nele (funciona em qualquer fase e com qualquer imagem de planta).
    void DescerPlantaNoVaso(Transform t)
    {
        if (!sr || !sr.sprite) return;

        DesenhoNoMundo(sr.sprite, transform, out Vector2 vasoMin, out Vector2 vasoMax);
        DesenhoNoMundo(plantaRenderer.sprite, t, out Vector2 plantaMin, out Vector2 plantaMax);

        float ajuste = ajusteBaseLuzPorFase != null && ajusteBaseLuzPorFase.Length > 0
            ? ajusteBaseLuzPorFase[Mathf.Clamp(Fase, 0, ajusteBaseLuzPorFase.Length - 1)] : 0f;
        float alvoY = Mathf.LerpUnclamped(vasoMin.y, vasoMax.y, basePlantaNoVasoLuz + ajuste);
        float alvoX = (vasoMin.x + vasoMax.x) / 2f;
        Vector3 p = t.position;
        p.x += alvoX - (plantaMin.x + plantaMax.x) / 2f;
        p.y += alvoY - plantaMin.y;
        t.position = p;
    }

    // Caixa (mundo) só da parte desenhada do sprite, sem o espaço transparente
    static void DesenhoNoMundo(Sprite sprite, Transform dono, out Vector2 min, out Vector2 max)
    {
        var v = sprite.vertices;
        if (v == null || v.Length == 0) { var b = sprite.bounds; v = new[] { (Vector2)b.min, (Vector2)b.max }; }
        min = new Vector2(float.MaxValue, float.MaxValue);
        max = new Vector2(float.MinValue, float.MinValue);
        foreach (var p in v)
        {
            Vector2 w = dono.TransformPoint(p);
            min = Vector2.Min(min, w);
            max = Vector2.Max(max, w);
        }
    }

    // Vaso visível mais perto do ponto (mundo), dentro do raioPlantio dele. null = nenhum perto.
    public static Vaso MaisPerto(Vector2 ponto)
    {
        Vaso melhor = null;
        float menor = float.MaxValue;
        foreach (var v in todos)
        {
            if (v == null || !v.isActiveAndEnabled) continue;
            float d = Vector2.Distance(ponto, v.transform.position);
            if (d <= v.raioPlantio && d < menor) { menor = d; melhor = v; }
        }
        return melhor;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green; // mostra no editor o alcance do plantio
        Gizmos.DrawWireSphere(transform.position, raioPlantio);
    }

    // Chamado pelo InventorySlot quando uma semente é solta perto do vaso.
    // Retorna true se plantou (aí o inventário consome 1 unidade).
    public bool Plantar(ItemData item)
    {
        if (item == null || !item.ehSemente || Semente != null) return false;

        Semente = item;
        Fase = 0;
        Agua = 0f;
        Luz = 0f; // a luz começa no 0% e o jogador ajusta pelo painel
        cresceuHoje = true; // no dia do plantio ela não cresce, só recebe água
        AtualizarPlanta();
        AtualizarVisual();  // começa sem água: aparece a sede
        return true;
    }

    void Encaixar()
    {
        Transform novo = HolderMaisPerto();

        // Soltou em um slot: passa a ser o novo. Soltou fora: continua no anterior.
        if (novo != null && novo != holderAtual)
        {
            // Slot ocupado: troca de lugar com o vaso que está lá
            var outro = OcupanteDe(novo);
            if (outro != null)
            {
                if (holderAtual == null) novo = null; // sem slot para trocar: não encaixa
                else outro.holderAtual = holderAtual;
            }
            if (novo != null) holderAtual = novo;
        }

        if (holderAtual != null)
            SeguirHolder();
    }
}
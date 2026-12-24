using UnityEngine;

/// <summary>
/// Colours, shapes and rhythm of every strike made of Ico's scales. Presentation only: reach, width, radius and the
/// instant of each impact always come from the strike itself, never from here.
/// </summary>
[CreateAssetMenu(menuName = "Tech Guy/Effects/Ico Scale Look")]
public sealed class IcoScaleLook : ScriptableObject
{
    public const string ResourcePath = "Combat/IcoScaleLook";

    [Header("Shaders")]
    public Shader scaleShader;
    [Tooltip("Repinta os avisos de ataque inimigo onde uma escama passaria por cima deles.")]
    public Shader warningShader;
    [Tooltip("Marca onde o aviso é mesmo visível, para ele não aparecer através de uma parede.")]
    public Shader warningMarkShader;

    [Header("Cores")]
    public Color shadow = new Color32(0x38, 0x00, 0x80, 0xFF);
    public Color main = new Color32(0x70, 0x00, 0xF8, 0xFF);
    public Color ground = new Color32(0x78, 0x58, 0xF8, 0xFF);
    public Color lightFacet = new Color32(0xB0, 0x80, 0xF8, 0xFF);
    public Color edge = new Color32(0xF7, 0xE8, 0xFF, 0xFF);
    public Color trail = new Color32(0xD6, 0xC9, 0xFF, 0xFF);
    public Color crack = new Color32(0x0F, 0x09, 0x2B, 0xFF);
    [ColorUsage(false, true)] public Color star = new Color32(0x4D, 0xDB, 0xFF, 0xFF);
    [ColorUsage(false, true), Tooltip("Acima de 1 acende o bloom da sala.")] public Color starCore = new Color(1.6f, 1.6f, 1.6f, 1f);
    public Color ink = new Color32(0x05, 0x03, 0x0F, 0xFF);
    [Range(0f, .06f)] public float inkWidth = .02f;

    [Header("Impacto")]
    [Tooltip("0 = câmera parada.")]
    [Range(0f, 1f)] public float shake = 1f;
    [Tooltip("Metros que a câmera desloca no impacto forte.")]
    [Range(0f, .3f)] public float kick = .11f;
    [Min(.01f)] public float kickSeconds = .24f;
    [Tooltip("Clarão do punho e da ponta no impacto. O hitstop congela esse quadro: alto demais, lava o roxo.")]
    [Range(0f, 1f)] public float impactFlash = .06f;
    [Min(0f)] public float lightStar = .3f;
    [Min(0f)] public float strongStar = .62f;

    [Header("Finalizadores: carga")]
    [Tooltip("Instante parado entre o fim da carga e a saída do golpe.")]
    [Min(0f)] public float silence = .05f;
    [Tooltip("Metros de tremor no fim da carga.")]
    [Range(0f, .15f)] public float chargeTremble = .05f;
    [Tooltip("Brilho no fim da carga. Alto demais lava o roxo.")]
    [Range(0f, .6f)] public float chargeGlow = .3f;
    [Header("Finalizadores: impacto")]
    [Tooltip("Duração do contorno branco no golpe e em quem apanha. Não segue o hitstop: .03 são 2 quadros a 60.")]
    [Range(0f, .08f)] public float contrastSeconds = .03f;
    [Tooltip("Raio de uma mancha preta atrás do golpe nesses quadros, em metros. 0 = sem mancha.")]
    [Min(0f)] public float contrastBurst = 0f;
    [Tooltip("Raio do segundo tempo da estrela.")]
    [Min(0f)] public float finisherStar = .9f;
    [Tooltip("Vezes o tremor base.")]
    [Min(0f)] public float finisherKick = 1.9f;
    [Tooltip("Metros que a câmera se aproxima no quadro do dano e volta.")]
    [Range(0f, 1f)] public float finisherZoom = .3f;
    [Tooltip("Quanto o punho amassa no contato. O hitstop segura esse quadro.")]
    [Range(0f, .6f)] public float finisherSquash = .36f;
    [Tooltip("Tamanho do punho final do E por metro até o alvo, até o tamanho cheio.")]
    [Range(.3f, 1.5f)] public float fistRoom = .74f;
    [Tooltip("Metros que o corpo do inimigo cede e volta. Só desenho: o empurrão do jogo não muda.")]
    [Range(0f, 1f)] public float struckPush = .38f;
    [Tooltip("Metros que o corpo do inimigo treme no lugar durante o hitstop.")]
    [Range(0f, .3f)] public float struckShiver = .13f;
    [Tooltip("Largura em metros do contorno branco do inimigo no acerto. 0 = nada.")]
    [Range(0f, .08f)] public float struckLine = .045f;
    [Tooltip("Metros por segundo das lascas que voam.")]
    [Min(0f)] public float shardSpeed = 6.5f;
    [Tooltip("Atraso entre uma fileira da onda e a próxima.")]
    [Min(0f)] public float waveDelay = .035f;
    [Min(0f)] public float waveHold = .07f;
    [Min(.02f)] public float waveSink = .16f;

    [Header("Básico")]
    [Min(.1f)] public float basicFist = .45f;
    [Min(.1f)] public float basicCross = .65f;
    [Tooltip("Terceiro soco, montado com as escamas dos dois anteriores.")]
    [Min(.1f)] public float basicFinal = 1.2f;
    [Min(.02f)] public float basicFlight = .08f;
    [Min(.02f)] public float basicFinalFlight = .14f;
    [Tooltip("Segundos que o punho dos dois primeiros fica depois do contato.")]
    [Min(0f)] public float basicHold = .05f;
    [Min(0f)] public float basicStar = .2f;
    [Min(0f)] public float basicFinalStar = .5f;
    [Tooltip("Altura das escamas do estouro.")]
    [Min(.05f)] public float basicWave = .5f;
    [Tooltip("Reação do inimigo nos dois primeiros, em relação à de um finalizador.")]
    [Range(0f, 1f)] public float basicJolt = .3f;
    [Range(0f, 1f)] public float basicFinalJolt = .7f;
    [Tooltip("Vezes o tremor base, só no terceiro.")]
    [Min(0f)] public float basicKick = .7f;

    [Header("Avanço")]
    [Tooltip("Comprimento da ponta em repouso. No impacto ela estica até o alcance real.")]
    [Min(.2f)] public float lanceLength = 1.4f;
    [Min(.05f)] public float lanceRadius = .46f;
    [Tooltip("Metros à frente do punho onde a ponta começa, para não nascer dentro do corpo.")]
    [Min(0f)] public float lanceAhead = .22f;
    [Tooltip("Vezes o comprimento da ponta no golpe final. Nunca passa do alcance real.")]
    [Range(1f, 3f)] public float lanceFinal = 1.75f;
    [Tooltip("Vezes a largura da ponta no golpe final.")]
    [Range(1f, 3f)] public float lanceFinalWidth = 1.5f;
    [Tooltip("Segundos que a ponta grande fica antes de se partir.")]
    [Min(.01f)] public float lanceFinalHold = .09f;
    [Tooltip("Distância mínima entre as lascas do rastro.")]
    [Min(.08f)] public float trailStep = .24f;
    [Tooltip("Segundos até a última lasca cair ou voltar ao braço.")]
    [Min(.1f)] public float trailReturn = .5f;

    [Header("Abalo")]
    [Min(.2f)] public float nearHeight = .72f;
    [Min(.2f)] public float farHeight = 1.7f;
    [Tooltip("Altura das escamas do primeiro impacto.")]
    [Min(.05f)] public float lightHeight = .42f;
    [Tooltip("Atraso entre uma fileira e a próxima, de perto para longe.")]
    [Min(0f)] public float rowDelay = .03f;
    [Min(.02f)] public float sproutSeconds = .1f;
    [Min(0f)] public float sproutHold = .2f;
    [Min(.02f)] public float sinkSeconds = .22f;
    [Min(.1f)] public float ringHeight = .95f;

    [Header("Sequência")]
    [Tooltip("Largura de cada punho pequeno, em metros.")]
    [Min(.1f)] public float fist = .66f;
    [Tooltip("Segundos que cada punho pequeno fica no lugar depois do contato: é o que põe vários em volta do alvo.")]
    [Min(.02f)] public float fistHold = .2f;
    [Tooltip("Largura do último punho, o que tem o olho.")]
    [Min(.1f)] public float strongFist = 1.7f;
    [Tooltip("Segundos do braço até o alvo. O contato é sempre no instante do dano.")]
    [Min(.02f)] public float fistFlight = .115f;
    [Min(.02f)] public float strongFlight = .085f;
    [Tooltip("Tamanho do punho no braço ao fim da carga, em relação ao do impacto.")]
    [Range(.2f, 1f)] public float chargedFist = .62f;
    [Tooltip("Segundos até as escamas do punho voltarem ao braço.")]
    [Min(.05f)] public float fistReturn = .25f;
    [Header("Furacão")]
    [Min(.1f)] public float orbitFist = .78f;
    [Tooltip("Graus por segundo da órbita. Só desenho: o giro do Dante e o dano não mudam.")]
    [Min(0f)] public float orbitDegrees = 420f;

    [Header("Asura")]
    [Tooltip("Largura do punho com até 6 alvos.")]
    [Min(.1f)] public float asuraFist = 1.2f;
    [Tooltip("Largura do punho com 16 alvos.")]
    [Min(.1f)] public float asuraFistCrowd = .75f;
    [Tooltip("Punhos do Asura a menos desta distância são desenhados atrás de Dante. 0 desliga.")]
    [Min(0f)] public float asuraBehind;
    [Tooltip("Punhos que sobram e fecham em leque no alvo principal.")]
    [Min(.1f)] public float asuraSpareFist = .52f;
    [Tooltip("Segundos do braço até os alvos. Todos chegam no instante do dano.")]
    [Min(.02f)] public float asuraFlight = .06f;
    [Min(.1f)] public float asuraPetal = .62f;
    [Min(0f)] public float asuraStar = .62f;
    [Tooltip("Vezes o tremor dos outros golpes.")]
    [Min(0f)] public float asuraKick = 2.2f;
    [Tooltip("Metros que a câmera se aproxima no soco e volta. 0 = sem zoom.")]
    [Range(0f, 1.5f)] public float asuraZoom = .55f;
    [Tooltip("Vezes a força do impacto dos outros finalizadores.")]
    [Min(.1f)] public float asuraPower = 1.3f;
    [Min(.5f)] public float colossalFist = 2.6f;

    /// <summary>Goes up when the Inspector changes something, so the live material follows it.</summary>
    public int Version { get; private set; }
    private void OnValidate() => Version++;

    public static IcoScaleLook Load() => Resources.Load<IcoScaleLook>(ResourcePath);

    public void Apply(Material material)
    {
        material.SetColor("_Shadow", shadow); material.SetColor("_Main", main); material.SetColor("_Ground", ground);
        material.SetColor("_Light", lightFacet); material.SetColor("_Edge", edge); material.SetColor("_Trail", trail);
        material.SetColor("_Crack", crack); material.SetColor("_Star", star); material.SetColor("_Core", starCore);
        material.SetColor("_Ink", ink); material.SetFloat("_InkWidth", inkWidth);
    }
}

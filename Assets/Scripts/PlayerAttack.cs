using System.Collections;
using System.Collections.Generic;
using Cainos.PixelArtTopDown_Basic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class PlayerAttack : MonoBehaviour
{
    public float initialTimeAttack = 0.5f;
    public float timeAttack;
    public float attackDamage = 20; // Degats de base de l'attaque

    [Header("Combo 3 coups et fente post-esquive")]
    [Tooltip("Fenetre de temps pour enchainer le coup suivant du combo.")]
    public float fenetreCombo = 0.95f;
    [Tooltip("Fenetre apres la fin d'une esquive pour declencher une fente critique.")]
    public float fenetreFenteEsquive = 0.38f;
    [Tooltip("Tampon d'entree (input buffering) pour enchainer les clics sans perte.")]
    public float dureeTamponClic = 0.14f;

    /// <summary>Zone de coup orientee vers la souris. Laissee vide, cherche l'enfant "attackArea" puis l'enfant 0.</summary>
    public GameObject attackArea;
    public Animator animator;

    /// <summary>
    /// Source de la direction de visee. Laissee vide, elle est recuperee sur le meme objet.
    /// </summary>
    public OrientationSouris orientationSouris;

    /// <summary>Etape courante du combo (1, 2 ou 3) — utile pour la verification ou un retour UI.</summary>
    public int EtapeComboCourante => etapeCombo;

    private int etapeCombo = 0;
    private float tempsDernierCoup = -10f;
    private float tamponClicTimer = 0f;
    private SpriteRenderer slashVisual;
    private Vector3 slashEchelleBase = Vector3.one;
    private Vector3 attackAreaEchelleBase = Vector3.one;
    private float initialTimeAttackBase = -1f;
    private float bonusDegatsApplique = 0f;
    private PlayerMovement playerMovement;

    /// <summary>Synchronise les degats hors bonus de run (appele par PlayerLevel au chargement de scene).</summary>
    public void DefinirDegatsDeBase(float degatsBase)
    {
        attackDamage = Mathf.Max(1f, degatsBase) + EtatRunJoueur.BonusDegats;
        bonusDegatsApplique = EtatRunJoueur.BonusDegats;
    }

    /// <summary>Applique de maniere idempotente les Marques de Veillee de la run courante.</summary>
    public void AppliquerModificateursRun()
    {
        if (initialTimeAttackBase < 0f) initialTimeAttackBase = initialTimeAttack;
        initialTimeAttack = Mathf.Max(0.18f, initialTimeAttackBase * EtatRunJoueur.MultCadenceAttaque);

        float deltaDegats = EtatRunJoueur.BonusDegats - bonusDegatsApplique;
        if (Mathf.Abs(deltaDegats) > 0.001f)
        {
            attackDamage += deltaDegats;
            bonusDegatsApplique = EtatRunJoueur.BonusDegats;
        }

        if (attackArea != null)
        {
            attackArea.transform.localScale = attackAreaEchelleBase * EtatRunJoueur.MultPorteeEpee;
        }
    }

    void Start()
    {
        if (attackArea == null)
        {
            Transform trouve = transform.Find("attackArea");
            if (trouve != null) attackArea = trouve.gameObject;
            else if (transform.childCount > 0) attackArea = transform.GetChild(0).gameObject;
        }

        if (attackArea != null)
        {
            attackAreaEchelleBase = attackArea.transform.localScale;
            Transform sv = attackArea.transform.Find("SlashVisual");
            if (sv != null)
            {
                slashVisual = sv.GetComponent<SpriteRenderer>();
                slashEchelleBase = sv.localScale;
            }
        }

        if (animator == null) animator = GetComponent<Animator>();
        if (orientationSouris == null) orientationSouris = GetComponent<OrientationSouris>();
        playerMovement = GetComponent<PlayerMovement>();
        AppliquerModificateursRun();
    }

    void Update()
    {
        bool peutAgir = !DialogueUI.IsOpen && !PauseMenu.gameIsPaused && !ChoixAmeliorationUI.EstOuvert
            && (PlayerHealth.instance == null || !PlayerHealth.instance.EstMort);

        if (!peutAgir)
        {
            tamponClicTimer = 0f;
            if (attackArea != null) attackArea.SetActive(false);
            if (animator != null) animator.SetBool("IsAttack", false);
            return;
        }

        Mouse souris = Mouse.current;
        bool clicGauche = souris != null && souris.leftButton.wasPressedThisFrame;

        EventSystem interfaceJeu = EventSystem.current;
        bool surInterface = interfaceJeu != null && interfaceJeu.IsPointerOverGameObject();

        if (clicGauche && !surInterface)
        {
            tamponClicTimer = dureeTamponClic;
        }
        else if (tamponClicTimer > 0f)
        {
            tamponClicTimer -= Time.deltaTime;
        }

        if (tamponClicTimer > 0f && timeAttack <= 0f)
        {
            tamponClicTimer = 0f;
            Attack();
            if (animator != null) animator.SetBool("IsAttack", true);
        }
        else
        {
            timeAttack -= Time.deltaTime;
        }

        if (timeAttack < 0f)
        {
            if (animator != null) animator.SetBool("IsAttack", false);
            if (attackArea != null) attackArea.SetActive(false);
        }
    }

    /// <summary>
    /// Oriente la hitbox dans la direction visee, puis ouvre le coup :
    ///  - Fente post-esquive (1,45x, arc cyan-or, fort recul) dans les 0,38 s apres une esquive ;
    ///  - Sinon combo 3 coups (1,00x -> 1,15x revers rapide -> 1,55x grande taille doree).
    /// </summary>
    public void Attack()
    {
        Vector2 dir = Vector2.zero;
        if (orientationSouris != null)
        {
            dir = orientationSouris.DirectionVersSouris();
        }

        if (dir == Vector2.zero && animator != null)
        {
            dir.x = animator.GetFloat("Horizontal");
            dir.y = animator.GetFloat("Vertical");
        }
        if (dir == Vector2.zero) dir = Vector2.right;

        if (attackArea == null) return;

        bool estFente = playerMovement != null && playerMovement.ConsommerFenteEsquive(fenetreFenteEsquive);
        float multDegats;
        float multDelai;
        float forceRecul;
        float pasEnAvant;

        if (estFente)
        {
            etapeCombo = 0;
            multDegats = 1.45f * EtatRunJoueur.MultFenteEsquive;
            multDelai = 0.88f;
            forceRecul = 5.0f;
            pasEnAvant = 0.34f;
        }
        else
        {
            if (Time.time - tempsDernierCoup > fenetreCombo) etapeCombo = 0;
            etapeCombo = (etapeCombo % 3) + 1;

            if (etapeCombo == 1)
            {
                multDegats = 1.00f;
                multDelai = 0.96f;
                forceRecul = 2.4f;
                pasEnAvant = 0.12f;
            }
            else if (etapeCombo == 2)
            {
                multDegats = 1.15f;
                multDelai = 0.84f;
                forceRecul = 2.8f;
                pasEnAvant = 0.16f;
            }
            else
            {
                // 3e coup : grande taille doree plus puissante avec recul marque
                multDegats = 1.55f;
                multDelai = 1.12f;
                forceRecul = 5.8f;
                pasEnAvant = 0.24f;
            }
        }

        tempsDernierCoup = Time.time;

        if (playerMovement != null && pasEnAvant > 0f)
        {
            playerMovement.ImpulsionAttaque(dir, pasEnAvant);
        }

        // Retour visuel immediat sur l'arc d'epee (taille, sens du revers et teinte)
        if (slashVisual != null)
        {
            if (estFente)
            {
                slashVisual.transform.localScale = new Vector3(slashEchelleBase.x * 1.38f, slashEchelleBase.y * 0.92f, 1f);
                slashVisual.color = new Color(0.56f, 0.96f, 1.00f, 1f);
            }
            else if (etapeCombo == 2)
            {
                slashVisual.transform.localScale = new Vector3(slashEchelleBase.x * 1.06f, -slashEchelleBase.y, 1f);
                slashVisual.color = new Color(1.00f, 0.95f, 0.82f, 1f);
            }
            else if (etapeCombo == 3)
            {
                slashVisual.transform.localScale = new Vector3(slashEchelleBase.x * 1.30f, slashEchelleBase.y * 1.28f, 1f);
                slashVisual.color = new Color(1.00f, 0.86f, 0.30f, 1f);
            }
            else
            {
                slashVisual.transform.localScale = slashEchelleBase;
                slashVisual.color = Color.white;
            }
        }

        attackArea.SetActive(true);
        SfxProceduraux.JouerCoupEpee();

        AttackArea zone = attackArea.GetComponent<AttackArea>();
        if (zone != null)
        {
            zone.NouveauCoup(multDegats, forceRecul, dir, estFente);
        }

        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        attackArea.transform.rotation = Quaternion.Euler(0f, 0f, angle);

        timeAttack = initialTimeAttack * multDelai;
    }
}

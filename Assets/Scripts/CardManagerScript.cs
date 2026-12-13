using NUnit.Framework;
using System;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.UIElements.UxmlAttributeDescription;
using UnityEngine.EventSystems;
using TMPro;
using UnityEngine.SceneManagement;



public class CardManagerScript : MonoBehaviour
{
    public enum TurnPhase
    {
        PickupPhase,
        PlayPhase
    }

    [Header("Next Level Name")]
    public String nextLevel;

    [Header("Current Phase")]
    public TurnPhase currentPhase = TurnPhase.PickupPhase;
    public bool autoEnterPlayPhaseAfterGravePick = true; // Set false if using an "End Pickup" button

    [Header("Board & Pile Setup")]
    public List<GameObject> fieldCards = new List<GameObject>();
    public GameObject playerGravePile;
    public List<GameObject> graveCards = new List<GameObject>();
    public Transform pileDisplayPosition;
    public Transform handPosition;
    public Transform battlefieldPosition; // Empty GameObject where played cards land
    public GameObject enemyGravePile;

    [Header("Layout Settings")]
    public float maxDisplayWidth = 10f;
    public float idealDisplaySpacing = 2.0f;
    public float handSpacing = 1.5f;
    public float battlefieldSpacing = 2.0f;

    [Header("Field Card Highlight")]
    public Color highlightColor = new Color(1f, 0.92f, 0.4f, 1f);
    public float pulseSpeed = 4f;
    public float pulseScaleAmount = 0.06f;

    [Header("Target Selection Highlight")]
    public Color targetHighlightColor = new Color(1f, 0.35f, 0.35f, 1f);

    [Header("Player Resources")]
    public int currentResources = 3;
    public int maxResources = 3;
    public int maxResourceCap = 10;
    public TMP_Text resourceText; // Drag your Resource TextMeshPro UI object here



    [Header("Enemy Return Prompt")]
    public GameObject returnEnemyPromptPanel;      // Drag your UI confirmation Panel here
    public List<GameObject> enemyGraveCards = new List<GameObject>(); // Enemy cards eligible to return
    public List<GameObject> enemyFieldCards = new List<GameObject>(); // Enemy cards currently on battlefield
    public Transform enemyBattlefieldPosition;     // Empty GameObject where returned enemy card goes
    public float enemyBattlefieldSpacing = 2.0f;

    [Header("Enemy Player & Combat")]
    public GameObject enemyPlayerObject;
    public int enemyPlayerHealth = 20;
    public TMP_Text enemyHealthText; // Drag your Enemy Health TextMeshPro object here
    public Color attackerSelectedColor = new Color(0.4f, 0.9f, 1f, 1f);


    private List<GameObject> handCards = new List<GameObject>();
    private Dictionary<GameObject, Vector3> originalScales = new Dictionary<GameObject, Vector3>();
    private bool isPileOpen = false;

    private bool isAwaitingPrompt = false;
    private CardEffect pendingPromptCard = null;
    private bool targetEnemyCardsOnly = true;

    private bool isSelectingDamageTarget = false;
    private int pendingDamageAmount = 0;
    private GameObject pendingSpellCard = null;

    private GameObject selectedAttacker = null;

    [Header("Buff Selection Highlight")]
    public Color buffHighlightColor = new Color(0.35f, 1f, 0.45f, 1f); // Green glow for Invigorate targets
                                                                       // Snapshot of where every card started at the beginning of the turn
    private HashSet<GameObject> initialFieldCards = new HashSet<GameObject>();
    private HashSet<GameObject> initialGraveCards = new HashSet<GameObject>();
    private HashSet<GameObject> initialHandCards = new HashSet<GameObject>();
    private HashSet<GameObject> initialEnemyFieldCards = new HashSet<GameObject>();
    private HashSet<GameObject> initialEnemyGraveCards = new HashSet<GameObject>();

    // Tracks every enemy card that was on the field at any point during this turn
    private HashSet<GameObject> enemiesOnFieldThisTurn = new HashSet<GameObject>();

    private bool isSelectingBuffTarget = false;

    [Header("End of Turn UI")]
    public GameObject victoryPanel; // Drag your Victory UI Panel here
    public GameObject failPanel;    // Drag your Fail / Try Again UI Panel here

    private bool isGameOver = false;

    [Header("Evangelize Kicker Prompt")]
    public GameObject evangelizePromptPanel; // Optional UI Panel asking "Pay +4 resources to double ALL creatures?"

    private string pendingBuffType = ""; // "Invigorate", "Amplify", or "EvangelizeSingle"
    private bool isSelectingKillingBlowSource = false;
    private bool isSelectingKillingBlowTarget = false;
    private GameObject killingBlowSourceCreature = null;

    // Tracks enemy cards that have already been recurred this turn
    private HashSet<GameObject> recurredEnemiesThisTurn = new HashSet<GameObject>();

    // Stores the attacker while waiting for the player to decide whether to recur a blocker
    private GameObject pendingCombatAttacker = null;
    private GameObject pendingCombatBlockerCandidate = null;

    [Header("Sound Effects")]
    public AudioSource sfxSource;     // Drag an AudioSource component here
    public AudioClip playCardClip;    // Sound effect when a card is played to the battlefield
    public AudioClip attackClip;      // Sound effect when a creature attacks
    public AudioClip advancePhaseClip; // Sound effect when moving from Pickup Phase to Play Phase
    public AudioClip victoryClip;      // Sound effect when the player wins at the end of Play Phase
    public AudioClip failClip;


    void Start()
    {
        CacheCardScales(fieldCards);
        CacheCardScales(graveCards);
        CacheCardScales(enemyFieldCards);
        CacheCardScales(enemyGraveCards);

        StackGraveCards();
        UpdateEnemyHealthUI();
        UpdateResourceUI();
        RecordTurnStartState();

        if (victoryPanel != null) victoryPanel.SetActive(false);
        if (failPanel != null) failPanel.SetActive(false);
    }



    void Update()
    {
        if (currentPhase == TurnPhase.PickupPhase)
        {
            HighlightFieldCards();
        }
        else if (currentPhase == TurnPhase.PlayPhase)
        {
            if (isSelectingDamageTarget)
            {
                HighlightDamageTargets();
            }
            else if (isSelectingBuffTarget || isSelectingKillingBlowSource)
            {
                HighlightBuffTargets(); // Green pulse on friendly creatures you control
            }
            else if (isSelectingKillingBlowTarget)
            {
                HighlightAnyTarget(); // Red pulse on all creatures (player + enemy)
            }
            else if (selectedAttacker != null)
            {
                HighlightSelectedAttacker();
            }
        }



        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            CheckForClick();
        }
    }

    private void CacheCardScales(List<GameObject> cards)
    {
        foreach (GameObject card in cards)
        {
            if (card != null && !originalScales.ContainsKey(card))
            {
                originalScales[card] = card.transform.localScale;
            }
        }
    }

    private void HighlightFieldCards()
    {
        if (fieldCards.Count == 0) return;

        float pulse = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;

        foreach (GameObject card in fieldCards)
        {
            if (card == null) continue;

            if (originalScales.TryGetValue(card, out Vector3 baseScale))
            {
                card.transform.localScale = baseScale * (1f + pulse * pulseScaleAmount);
            }

            foreach (SpriteRenderer sr in card.GetComponentsInChildren<SpriteRenderer>())
            {
                sr.color = Color.Lerp(Color.white, highlightColor, pulse);
            }
        }
    }

    private void HighlightDamageTargets()
    {
        List<GameObject> validTargets = targetEnemyCardsOnly ? enemyFieldCards : fieldCards;
        float pulse = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;

        foreach (GameObject card in validTargets)
        {
            if (card == null || card == pendingSpellCard) continue;

            if (originalScales.TryGetValue(card, out Vector3 baseScale))
            {
                card.transform.localScale = baseScale * (1f + pulse * pulseScaleAmount);
            }

            foreach (SpriteRenderer sr in card.GetComponentsInChildren<SpriteRenderer>())
            {
                sr.color = Color.Lerp(Color.white, targetHighlightColor, pulse);
            }
        }
    }

    private void HighlightSelectedAttacker()
    {
        if (selectedAttacker == null) return;

        float pulse = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;

        if (originalScales.TryGetValue(selectedAttacker, out Vector3 baseScale))
        {
            selectedAttacker.transform.localScale = baseScale * (1f + pulse * pulseScaleAmount);
        }

        foreach (SpriteRenderer sr in selectedAttacker.GetComponentsInChildren<SpriteRenderer>())
        {
            sr.color = Color.Lerp(Color.white, attackerSelectedColor, pulse);
        }
    }

    private void ClearHighlight(GameObject card)
    {
        if (card == null) return;

        if (originalScales.TryGetValue(card, out Vector3 baseScale))
        {
            card.transform.localScale = baseScale;
        }

        foreach (SpriteRenderer sr in card.GetComponentsInChildren<SpriteRenderer>())
        {
            sr.color = Color.white;
        }
    }

    private void ClearTargetHighlights()
    {
        List<GameObject> validTargets = targetEnemyCardsOnly ? enemyFieldCards : fieldCards;
        foreach (GameObject card in validTargets)
        {
            ClearHighlight(card);
        }
    }

    private void DeselectAttacker()
    {
        if (selectedAttacker != null)
        {
            ClearHighlight(selectedAttacker);
            selectedAttacker = null;
        }
    }

    private void CheckForClick()
    {
        if (isGameOver || isAwaitingPrompt) return;

        if (isAwaitingPrompt) return;
        if (Camera.main == null) return;

        Vector2 mouseScreenPos = Mouse.current.position.ReadValue();
        Vector2 worldPoint = Camera.main.ScreenToWorldPoint(mouseScreenPos);
        Collider2D[] hits = Physics2D.OverlapPointAll(worldPoint);

        if (currentPhase == TurnPhase.PickupPhase)
        {
            HandlePickupPhaseClick(hits);
        }
        else if (currentPhase == TurnPhase.PlayPhase)
        {
            HandlePlayPhaseClick(hits);
        }
    }

    private void HandlePickupPhaseClick(Collider2D[] hits)
    {
        // 1. Grave spread is open -> pick a card or close the spread
        if (isPileOpen)
        {
            foreach (Collider2D hit in hits)
            {
                GameObject matchedCard = FindMatchingCardInList(hit.gameObject, graveCards);
                if (matchedCard != null)
                {
                    PickCardFromPile(matchedCard);
                    return;
                }
            }

            StackGraveCards();
            return;
        }

        // 2. Pick up required field cards first
        foreach (Collider2D hit in hits)
        {
            GameObject matchedFieldCard = FindMatchingCardInList(hit.gameObject, fieldCards);
            if (matchedFieldCard != null)
            {
                PickFieldCard(matchedFieldCard);
                return;
            }
        }

        // 3. Click graveyard after field cards are cleared
        foreach (Collider2D hit in hits)
        {
            GameObject hitObj = hit.gameObject;
            if (IsObjectOrChildOf(hitObj, playerGravePile) || FindMatchingCardInList(hitObj, graveCards) != null)
            {
                if (fieldCards.Count > 0)
                {
                    Debug.Log("Pick up the card on your field before accessing your graveyard!");
                    return;
                }

                ShowGraveCards();
                return;
            }
        }
    }

    private void HandlePlayPhaseClick(Collider2D[] hits)
    {
        // 1A. Deadly Blow target selection (locked to enemyFieldCards OR player fieldCards)
        if (isSelectingDamageTarget)
        {
            System.Collections.Generic.List<GameObject> validTargetList = targetEnemyCardsOnly ? enemyFieldCards : fieldCards;

            foreach (Collider2D hit in hits)
            {
                GameObject targetCard = FindMatchingCardInList(hit.gameObject, validTargetList);
                if (targetCard != null && targetCard != pendingSpellCard)
                {
                    CardEffect targetEffect = targetCard.GetComponent<CardEffect>();
                    if (targetEffect != null)
                    {
                        // Non-combat damage (triggers Callous Carl if hit!)
                        targetEffect.TakeDamage(pendingDamageAmount, false);
                    }

                    ClearTargetHighlights();

                    if (pendingSpellCard != null)
                    {
                        SendPlayerCardToGrave(pendingSpellCard);
                        pendingSpellCard = null;
                    }

                    isSelectingDamageTarget = false;
                    pendingDamageAmount = 0;
                    return;
                }
            }

            Debug.Log(targetEnemyCardsOnly
                ? "Invalid target! Click an ENEMY card on the field."
                : "Invalid target! Click a PLAYER card on the field.");
            return;
        }

        // 1B. Buff target selection (Invigorate, Amplify, or single-target Evangelize)
        if (isSelectingBuffTarget)
        {
            foreach (Collider2D hit in hits)
            {
                GameObject targetCard = FindMatchingCardInList(hit.gameObject, fieldCards);
                if (targetCard != null && targetCard != pendingSpellCard)
                {
                    CardEffect targetEffect = targetCard.GetComponent<CardEffect>();
                    if (targetEffect != null && !targetEffect.isSpell)
                    {
                        if (pendingBuffType == "Invigorate")
                        {
                            targetEffect.hasInvigorate = true;
                            targetEffect.AddAttack(3);
                            Debug.Log("Invigorate applied to " + targetEffect.cardName + "! Attack is now " + targetEffect.attackPower + " with Trample.");
                        }
                        else if (pendingBuffType == "Amplify")
                        {
                            targetEffect.AddAttack(2);
                            Debug.Log("Amplify gave +2 power to " + targetEffect.cardName + "! Attack is now " + targetEffect.attackPower + ".");
                        }
                        else if (pendingBuffType == "EvangelizeSingle")
                        {
                            targetEffect.AddAttack(targetEffect.attackPower);
                            Debug.Log("Evangelize doubled " + targetEffect.cardName + "'s power to " + targetEffect.attackPower + "!");
                        }

                        ClearBuffHighlights();

                        if (pendingSpellCard != null)
                        {
                            SendPlayerCardToGrave(pendingSpellCard);
                            pendingSpellCard = null;
                        }

                        isSelectingBuffTarget = false;
                        pendingBuffType = "";
                        return;
                    }
                }
            }

            Debug.Log("Invalid target! Click one of your creatures on the field.");
            return;
        }

        // 1C. Killing Blow Step 1: Pick a friendly creature you control as the damage source
        if (isSelectingKillingBlowSource)
        {
            foreach (Collider2D hit in hits)
            {
                GameObject chosenCreature = FindMatchingCardInList(hit.gameObject, fieldCards);
                if (chosenCreature != null && chosenCreature != pendingSpellCard)
                {
                    CardEffect creatureEffect = chosenCreature.GetComponent<CardEffect>();
                    if (creatureEffect != null && !creatureEffect.isSpell)
                    {
                        killingBlowSourceCreature = chosenCreature;
                        isSelectingKillingBlowSource = false;
                        isSelectingKillingBlowTarget = true;

                        ClearBuffHighlights();
                        Debug.Log("Selected " + creatureEffect.cardName + " (" + creatureEffect.attackPower + " power). Now click ANY creature or the Enemy Player!");
                        return;
                    }
                }
            }

            Debug.Log("Killing Blow: Click a creature you control on the field first.");
            return;
        }

        // 1D. Killing Blow Step 2: Deal the chosen creature's power in non-combat damage to ANY creature
        // (Clicking the Enemy Player UI button is handled in OnEnemyPlayerClicked)
        if (isSelectingKillingBlowTarget)
        {
            // Check enemy creatures first, then player creatures (including Callous Carl!)
            GameObject targetCreature = null;

            foreach (Collider2D hit in hits)
            {
                targetCreature = FindMatchingCardInList(hit.gameObject, enemyFieldCards);
                if (targetCreature != null) break;

                GameObject friendlyTarget = FindMatchingCardInList(hit.gameObject, fieldCards);
                if (friendlyTarget != null && friendlyTarget != pendingSpellCard)
                {
                    targetCreature = friendlyTarget;
                    break;
                }
            }

            if (targetCreature != null && killingBlowSourceCreature != null)
            {
                CardEffect sourceEffect = killingBlowSourceCreature.GetComponent<CardEffect>();
                CardEffect targetEffect = targetCreature.GetComponent<CardEffect>();

                if (sourceEffect != null && targetEffect != null && !targetEffect.isSpell)
                {
                    int damage = sourceEffect.attackPower;
                    Debug.Log(sourceEffect.cardName + " deals " + damage + " non-combat damage to " + targetEffect.cardName + " via Killing Blow!");

                    // Non-combat damage (isCombatDamage = false) so Callous Carl gains power if targeted!
                    targetEffect.TakeDamage(damage, false);

                    ClearAllFieldHighlights();

                    if (pendingSpellCard != null)
                    {
                        SendPlayerCardToGrave(pendingSpellCard);
                        pendingSpellCard = null;
                    }

                    isSelectingKillingBlowTarget = false;
                    killingBlowSourceCreature = null;
                    return;
                }
            }

            // Don't log an error if the player clicked the Enemy Player UI button
            if (EventSystem.current != null && (EventSystem.current.IsPointerOverGameObject() || EventSystem.current.IsPointerOverGameObject(-1)))
            {
                return;
            }

            Debug.Log("Killing Blow: Click ANY creature on the field or the Enemy Player!");
            return;
        }

        // 2. Normal Play Phase: Select an attacker on your field
        foreach (Collider2D hit in hits)
        {
            GameObject clickedFieldCard = FindMatchingCardInList(hit.gameObject, fieldCards);
            if (clickedFieldCard != null)
            {
                SelectAttacker(clickedFieldCard);
                return;
            }
        }

        // 3. Normal Play Phase: Play a card from your hand
        foreach (Collider2D hit in hits)
        {
            GameObject matchedHandCard = FindMatchingCardInList(hit.gameObject, handCards);
            if (matchedHandCard != null)
            {
                DeselectAttacker();
                PlayCardToBattlefield(matchedHandCard);
                return;
            }
        }

        // 4. Ignore empty click deselect if clicking a UI button
        if (EventSystem.current != null && (EventSystem.current.IsPointerOverGameObject() || EventSystem.current.IsPointerOverGameObject(-1)))
        {
            return;
        }

        DeselectAttacker();
    }

    public void PickFieldCard(GameObject fieldCard)
    {
        if (!fieldCards.Contains(fieldCard)) return;
        fieldCards.Remove(fieldCard);
        ClearHighlight(fieldCard);
        AddCardToHand(fieldCard);
        TriggerCardPickupEffect(fieldCard);
        if (!isAwaitingPrompt && fieldCards.Count == 0 && graveCards.Count == 0)
        {
            EnterPlayPhase();
        }

    }
    public void PickCardFromPile(GameObject chosenCard)
    {
        if (!graveCards.Contains(chosenCard)) return;
        graveCards.Remove(chosenCard);
        StackGraveCards();
        AddCardToHand(chosenCard);
        TriggerCardPickupEffect(chosenCard);
        if (!isAwaitingPrompt && autoEnterPlayPhaseAfterGravePick && fieldCards.Count == 0)
        {
            EnterPlayPhase();
        }
    }
    private void TriggerCardPickupEffect(GameObject card)
    {
        CardEffect effect = card.GetComponent<CardEffect>();
        if (effect != null)
        {
            effect.OnPickup(this);
        }
    }
    public void PromptReturnEnemyCard(CardEffect sourceCard)
    {
        pendingPromptCard = sourceCard;
        if (enemyGraveCards.Count == 0)
        {
            Debug.Log("No enemy cards available to return. Deadly Blow will target player cards.");
            if (pendingPromptCard != null)
            {
                pendingPromptCard.returnedEnemyOnPickup = false;
                pendingPromptCard = null;
            }
            return;
        }
        isAwaitingPrompt = true;
        if (returnEnemyPromptPanel != null)
        {
            returnEnemyPromptPanel.SetActive(true);
        }
    }
    // Hook to UI "Yes" Button
    public void ConfirmReturnEnemyCard()
    {
        // Case A: Combat recur prompt during an attack
        if (pendingCombatAttacker != null && pendingCombatBlockerCandidate != null)
        {
            GameObject enemyCard = pendingCombatBlockerCandidate;
            enemyGraveCards.Remove(enemyCard);
            enemyFieldCards.Add(enemyCard);

            enemiesOnFieldThisTurn.Add(enemyCard);
            recurredEnemiesThisTurn.Add(enemyCard);

            CardEffect enemyEffect = enemyCard.GetComponent<CardEffect>();
            if (enemyEffect != null)
            {
                enemyEffect.InitializeStats();
                enemyEffect.ResetHealth();
            }

            enemyCard.SetActive(true);
            if (enemyBattlefieldPosition != null)
            {
                enemyCard.transform.position = new Vector3(
                    enemyBattlefieldPosition.position.x + (enemyFieldCards.Count - 1) * enemyBattlefieldSpacing,
                    enemyBattlefieldPosition.position.y,
                    -1f - (enemyFieldCards.Count * 0.05f)
                );
            }

            GameObject attackerToResolve = pendingCombatAttacker;
            pendingCombatAttacker = null;
            pendingCombatBlockerCandidate = null;
            isAwaitingPrompt = false;
            if (returnEnemyPromptPanel != null) returnEnemyPromptPanel.SetActive(false);

            Debug.Log("Recurred " + enemyCard.name + " to block!");
            ResolveCreatureAttack(attackerToResolve);
            return;
        }

        // Case B: Pickup prompt from Deadly Blow / Killing Blow
        if (enemyGraveCards.Count > 0)
        {
            GameObject enemyCard = enemyGraveCards[enemyGraveCards.Count - 1];
            enemyGraveCards.Remove(enemyCard);
            enemyFieldCards.Add(enemyCard);

            enemiesOnFieldThisTurn.Add(enemyCard);
            recurredEnemiesThisTurn.Add(enemyCard);

            CardEffect enemyEffect = enemyCard.GetComponent<CardEffect>();
            if (enemyEffect != null)
            {
                enemyEffect.InitializeStats();
                enemyEffect.ResetHealth();
            }

            enemyCard.SetActive(true);
            if (enemyBattlefieldPosition != null)
            {
                enemyCard.transform.position = new Vector3(
                    enemyBattlefieldPosition.position.x + (enemyFieldCards.Count - 1) * enemyBattlefieldSpacing,
                    enemyBattlefieldPosition.position.y,
                    -1f - (enemyFieldCards.Count * 0.05f)
                );
            }

            if (pendingPromptCard != null)
            {
                pendingPromptCard.returnedEnemyOnPickup = true;
            }
        }

        CloseEnemyReturnPrompt();
    }

    // Hook to UI "No" Button
    public void DeclineReturnEnemyCard()
    {
        // Case A: Declined combat recur -> resolve the attack normally
        if (pendingCombatAttacker != null)
        {
            GameObject attackerToResolve = pendingCombatAttacker;
            pendingCombatAttacker = null;
            pendingCombatBlockerCandidate = null;
            isAwaitingPrompt = false;
            if (returnEnemyPromptPanel != null) returnEnemyPromptPanel.SetActive(false);

            ResolveCreatureAttack(attackerToResolve);
            return;
        }

        // Case B: Declined pickup prompt
        if (pendingPromptCard != null)
        {
            pendingPromptCard.returnedEnemyOnPickup = false;
        }

        CloseEnemyReturnPrompt();
    }

    private void CloseEnemyReturnPrompt()
    {
        isAwaitingPrompt = false;
        pendingPromptCard = null;
        if (returnEnemyPromptPanel != null)
        {
            returnEnemyPromptPanel.SetActive(false);
        }
        if (autoEnterPlayPhaseAfterGravePick && fieldCards.Count == 0)
        {
            EnterPlayPhase();
        }
    }
    public void EnterPlayPhase()
    {
        isPileOpen = false;
        StackGraveCards();
        currentPhase = TurnPhase.PlayPhase;
        Debug.Log("Entered Play Phase!");
    }
    public void PlayCardToBattlefield(GameObject cardToPlay)
    {
        if (!handCards.Contains(cardToPlay)) return;

        CardEffect effect = cardToPlay.GetComponent<CardEffect>();
        int cost = effect != null ? effect.resourceCost : 0;

        if (currentResources < cost)
        {
            Debug.Log("Not enough resources to play " + cardToPlay.name + "! Need " + cost + ", have " + currentResources + ".");
            return;
        }

        // Spend the resources
        // Spend the resources and refresh UI
        currentResources -= cost;
        UpdateResourceUI();

        if (sfxSource != null && playCardClip != null)
        {
            sfxSource.PlayOneShot(playCardClip);
        }


        Debug.Log("Played " + cardToPlay.name + " for " + cost + " resources. Remaining: " + currentResources + "/" + maxResources);

        handCards.Remove(cardToPlay);
        fieldCards.Add(cardToPlay);

        if (!originalScales.ContainsKey(cardToPlay))
        {
            originalScales[cardToPlay] = cardToPlay.transform.localScale;
        }

        if (battlefieldPosition != null)
        {
            cardToPlay.transform.position = new Vector3(
                battlefieldPosition.position.x + (fieldCards.Count - 1) * battlefieldSpacing,
                battlefieldPosition.position.y,
                -1f - (fieldCards.Count * 0.05f)
            );
        }

        RefreshHandLayout();

        if (effect != null)
        {
            effect.ActivateEffect(this);
        }
    }

    public void BeginTargetSelection(int damageAmount, GameObject spellCard, bool enemyOnly)
    {
        targetEnemyCardsOnly = enemyOnly;
        List<GameObject> validTargets = targetEnemyCardsOnly ? enemyFieldCards : fieldCards;
        bool hasValidTarget = false;
        foreach (GameObject card in validTargets)
        {
            if (card != null && card != spellCard)
            {
                hasValidTarget = true;
                break;
            }
        }
        if (!hasValidTarget)
        {
            Debug.Log(targetEnemyCardsOnly
            ? "No enemy cards on the field to target!"
            : "No player cards on the field to target!");
            if (spellCard != null)
            {
                SendPlayerCardToGrave(spellCard);
            }
            return;
        }
        isSelectingDamageTarget = true;
        pendingDamageAmount = damageAmount;
        pendingSpellCard = spellCard;
        Debug.Log(targetEnemyCardsOnly
        ? "Select an ENEMY card on the field to deal " + damageAmount + " damage!"
        : "Select a PLAYER card on the field to deal " + damageAmount + " damage!");
    }
    private void SelectAttacker(GameObject creature)
    {
        CardEffect effect = creature.GetComponent<CardEffect>();
        if (effect == null || effect.isSpell)
        {
            Debug.Log(creature.name + " cannot attack.");
            return;
        }
        if (effect.hasAttackedThisTurn)
        {
            Debug.Log(creature.name + " has already attacked this turn!");
            return;
        }
        if (selectedAttacker == creature)
        {
            DeselectAttacker();
            return;
        }
        DeselectAttacker();
        selectedAttacker = creature;
        Debug.Log(creature.name + " selected! Click the Enemy Player to attack for " + effect.attackPower + " damage.");
    }

    public void HandleDefeatedCard(GameObject defeatedCard)
    {
        if (defeatedCard == null) return;
        ClearHighlight(defeatedCard);
        if (fieldCards.Contains(defeatedCard))
        {
            SendPlayerCardToGrave(defeatedCard);
        }
        else if (enemyFieldCards.Contains(defeatedCard))
        {
            SendEnemyCardToGrave(defeatedCard);
        }
        else
        {
            defeatedCard.SetActive(false);
        }
    }
    public void SendPlayerCardToGrave(GameObject playerCard)
    {
        if (playerCard == null) return;
        if (fieldCards.Contains(playerCard))
        {
            fieldCards.Remove(playerCard);
        }
        if (handCards.Contains(playerCard))
        {
            handCards.Remove(playerCard);
            RefreshHandLayout();
        }
        if (!graveCards.Contains(playerCard))
        {
            graveCards.Add(playerCard);
        }
        StackGraveCards();
        Debug.Log("Sent " + playerCard.name + " to the player graveyard!");
    }
    public void SendEnemyCardToGrave(GameObject enemyCard)
    {
        if (enemyCard == null) return;
        if (enemyFieldCards.Contains(enemyCard))
        {
            enemyFieldCards.Remove(enemyCard);
        }
        if (!enemyGraveCards.Contains(enemyCard))
        {
            enemyGraveCards.Add(enemyCard);
        }
        enemyCard.SetActive(true);
        if (enemyGravePile != null)
        {
            Vector3 gravePos = enemyGravePile.transform.position;
            enemyCard.transform.position = new Vector3(
            gravePos.x,
            gravePos.y,
            gravePos.z - (enemyGraveCards.Count * 0.05f)
            );
        }
    }
    private void AddCardToHand(GameObject card)
    {
        handCards.Add(card);
        card.SetActive(true);
        RefreshHandLayout();
    }
    private void RefreshHandLayout()
    {
        if (handPosition == null) return;
        for (int i = 0; i < handCards.Count; i++)
        {
            GameObject card = handCards[i];
            if (card == null) continue;
            card.transform.position = new Vector3(
            handPosition.position.x + i * handSpacing,
            handPosition.position.y,
            -2f - (i * 0.05f)
            );
        }
    }
    public void StackGraveCards()
    {
        isPileOpen = false;
        Vector3 stackPos = playerGravePile != null ? playerGravePile.transform.position : Vector3.zero;
        for (int i = 0; i < graveCards.Count; i++)
        {
            GameObject card = graveCards[i];
            if (card == null) continue;
            card.SetActive(true);
            card.transform.position = new Vector3(stackPos.x, stackPos.y, stackPos.z - (i + 1) * 0.05f);
        }
    }
    public void ShowGraveCards()
    {
        if (graveCards.Count == 0)
        {
            Debug.Log("Grave pile is empty!");
            return;
        }
        isPileOpen = true;
        Vector3 centerPos = pileDisplayPosition != null
        ? pileDisplayPosition.position
        : new Vector3(Camera.main.transform.position.x, Camera.main.transform.position.y, 0f);
        float spacing = idealDisplaySpacing;
        if (graveCards.Count > 1)
        {
            float totalWidth = (graveCards.Count - 1) * idealDisplaySpacing;
            if (totalWidth > maxDisplayWidth)
            {
                spacing = maxDisplayWidth / (graveCards.Count - 1);
            }
        }
        float startX = centerPos.x - ((graveCards.Count - 1) * spacing) / 2f;
        for (int i = 0; i < graveCards.Count; i++)
        {
            GameObject card = graveCards[i];
            if (card == null) continue;
            card.SetActive(true);
            card.transform.position = new Vector3(startX + (i * spacing), centerPos.y, -2f - (i * 0.05f));
        }
    }
    private GameObject FindMatchingCardInList(GameObject hitObj, System.Collections.Generic.List<GameObject> list)
    {
        Transform current = hitObj.transform;
        while (current != null)
        {
            if (list.Contains(current.gameObject))
                return current.gameObject;
            current = current.parent;
        }
        return null;
    }

    private bool IsObjectOrChildOf(GameObject hitObj, GameObject target)
    {
        if (target == null) return false;
        Transform current = hitObj.transform;
        while (current != null)
        {
            if (current.gameObject == target)
                return true;
            current = current.parent;
        }
        return false;
    }
    // Hook your UI "Advance Phase" Button's OnClick() event to this method
    public void AdvancePhase()
    {
        if (isGameOver || isAwaitingPrompt || isSelectingDamageTarget || isSelectingBuffTarget || isSelectingKillingBlowSource || isSelectingKillingBlowTarget)
        {
            Debug.Log("Finish your current action before advancing the phase!");
            return;
        }

        if (currentPhase == TurnPhase.PickupPhase)
        {
            if (fieldCards.Count > 0)
            {
                Debug.Log("Pick up the card(s) on your field before advancing to Play Phase!");
                return;
            }

            if (sfxSource != null && advancePhaseClip != null)
            {
                sfxSource.PlayOneShot(advancePhaseClip);
            }

            EnterPlayPhase();
        }
        else if (currentPhase == TurnPhase.PlayPhase)
        {
            DeselectAttacker();
            isGameOver = true;

            if (CheckWinCondition())
            {
                Debug.Log("VICTORY! All win conditions met!");
                if (sfxSource != null && victoryClip != null)
                {
                    sfxSource.PlayOneShot(victoryClip);
                }

                if (victoryPanel != null)
                {
                    victoryPanel.SetActive(true);
                }
            }
            else
            {
                Debug.Log("FAILED! Win conditions were not met by the end of the turn.");
                if (sfxSource != null && failClip != null)
                {
                    sfxSource.PlayOneShot(failClip);
                }

                if (failPanel != null)
                {
                    failPanel.SetActive(true);
                }
            }
        }
    }


    // Hook this up to a "Retry" / "Try Again" Button on your Fail Panel (or Victory Panel)
    public void RestartTurnScene()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }


    private void ResetAllCreatureAttacks()
    {
        foreach (GameObject card in fieldCards)
        {
            if (card != null) card.GetComponent<CardEffect>()?.ResetTurnState();
        }

        foreach (GameObject enemyCard in enemyFieldCards)
        {
            if (enemyCard != null) enemyCard.GetComponent<CardEffect>()?.ResetTurnState();
        }
    }

    // Hook your Enemy Player UI Button's OnClick() event to this method
    public void OnEnemyPlayerClicked()
    {
        if (isGameOver || isAwaitingPrompt) return;
        if (currentPhase != TurnPhase.PlayPhase) return;

        // If Killing Blow is waiting for a target, hitting the Enemy Player UI button resolves it!
        if (isSelectingKillingBlowTarget && killingBlowSourceCreature != null)
        {
            CardEffect sourceEffect = killingBlowSourceCreature.GetComponent<CardEffect>();
            if (sourceEffect != null)
            {
                DealDamageToEnemyPlayer(sourceEffect.attackPower);
            }

            ClearAllFieldHighlights();

            if (pendingSpellCard != null)
            {
                SendPlayerCardToGrave(pendingSpellCard);
                pendingSpellCard = null;
            }

            isSelectingKillingBlowTarget = false;
            killingBlowSourceCreature = null;
            return;
        }

        // Normal creature attack against the Enemy Player
        if (selectedAttacker != null && !isSelectingDamageTarget && !isSelectingBuffTarget && !isSelectingKillingBlowSource)
        {
            AttackEnemyPlayer(selectedAttacker);
        }
    }

    private void AttackEnemyPlayer(GameObject attacker)
    {
        CardEffect attackerEffect = attacker.GetComponent<CardEffect>();
        if (attackerEffect == null) return;

        // Check if an un-recurred enemy creature in the graveyard can be recurred and killed by this attack
        GameObject killableGraveEnemy = FindKillableUnrecurredEnemy(attackerEffect.attackPower);

        if (killableGraveEnemy != null && returnEnemyPromptPanel != null)
        {
            pendingCombatAttacker = attacker;
            pendingCombatBlockerCandidate = killableGraveEnemy;
            isAwaitingPrompt = true;
            returnEnemyPromptPanel.SetActive(true);

            Debug.Log("Prompting player: Recur " + killableGraveEnemy.name + " to block and die to " + attackerEffect.cardName + "?");
            return;
        }

        // Otherwise proceed straight to resolving the attack
        ResolveCreatureAttack(attacker);
    }

    private GameObject FindKillableUnrecurredEnemy(int attackerPower)
    {
        foreach (GameObject graveEnemy in enemyGraveCards)
        {
            if (graveEnemy == null) continue;

            // Must not have been recurred or been on the field yet this turn
            if (recurredEnemiesThisTurn.Contains(graveEnemy) || enemiesOnFieldThisTurn.Contains(graveEnemy))
            {
                continue;
            }

            CardEffect enemyEffect = graveEnemy.GetComponent<CardEffect>();
            if (enemyEffect != null && !enemyEffect.isSpell)
            {
                enemyEffect.InitializeStats();
                if (attackerPower >= enemyEffect.maxHealth)
                {
                    return graveEnemy;
                }
            }
        }

        return null;
    }



    private void UpdateEnemyHealthUI()
    {
        if (enemyHealthText != null)
        {
            enemyHealthText.text = "Enemy HP: " + enemyPlayerHealth;
        }
    }
    public void BeginBuffSelection(GameObject spellCard)
    {
        bool hasCreatureOnField = false;
        foreach (GameObject card in fieldCards)
        {
            if (card == null || card == spellCard) continue;
            CardEffect effect = card.GetComponent<CardEffect>();
            if (effect != null && !effect.isSpell)
            {
                hasCreatureOnField = true;
                break;
            }
        }

        if (!hasCreatureOnField)
        {
            Debug.Log("No friendly creatures on the field to cast Invigorate on!");
            if (spellCard != null) SendPlayerCardToGrave(spellCard);
            return;
        }

        isSelectingBuffTarget = true;
        pendingBuffType = "Invigorate";
        pendingSpellCard = spellCard;
        Debug.Log("Select a friendly creature on the field to grant Invigorate!");
    }

    private void HighlightBuffTargets()
    {
        float pulse = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;

        foreach (GameObject card in fieldCards)
        {
            if (card == null || card == pendingSpellCard) continue;
            CardEffect effect = card.GetComponent<CardEffect>();
            if (effect == null || effect.isSpell) continue;

            if (originalScales.TryGetValue(card, out Vector3 baseScale))
            {
                card.transform.localScale = baseScale * (1f + pulse * pulseScaleAmount);
            }

            foreach (SpriteRenderer sr in card.GetComponentsInChildren<SpriteRenderer>())
            {
                sr.color = Color.Lerp(Color.white, buffHighlightColor, pulse);
            }
        }
    }

    private void ClearBuffHighlights()
    {
        foreach (GameObject card in fieldCards)
        {
            ClearHighlight(card);
        }
    }
    // Pulses ALL creatures on both sides of the battlefield when Killing Blow is choosing any target
    private void HighlightAnyTarget()
    {
        float pulse = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f;

        foreach (GameObject card in fieldCards)
        {
            if (card == null || card == pendingSpellCard) continue;
            CardEffect effect = card.GetComponent<CardEffect>();
            if (effect == null || effect.isSpell) continue;

            PulseCardVisual(card, targetHighlightColor, pulse);
        }

        foreach (GameObject enemyCard in enemyFieldCards)
        {
            if (enemyCard == null) continue;
            CardEffect effect = enemyCard.GetComponent<CardEffect>();
            if (effect == null || effect.isSpell) continue;

            PulseCardVisual(enemyCard, targetHighlightColor, pulse);
        }
    }

    private void PulseCardVisual(GameObject card, Color glowColor, float pulse)
    {
        if (originalScales.TryGetValue(card, out Vector3 baseScale))
        {
            card.transform.localScale = baseScale * (1f + pulse * pulseScaleAmount);
        }

        foreach (SpriteRenderer sr in card.GetComponentsInChildren<SpriteRenderer>())
        {
            sr.color = Color.Lerp(Color.white, glowColor, pulse);
        }
    }

    private void ClearAllFieldHighlights()
    {
        foreach (GameObject card in fieldCards) ClearHighlight(card);
        foreach (GameObject enemyCard in enemyFieldCards) ClearHighlight(enemyCard);
    }

    private void RecordTurnStartState()
    {
        initialFieldCards = new HashSet<GameObject>(fieldCards);
        initialGraveCards = new HashSet<GameObject>(graveCards);
        initialHandCards = new HashSet<GameObject>(handCards);
        initialEnemyFieldCards = new HashSet<GameObject>(enemyFieldCards);
        initialEnemyGraveCards = new HashSet<GameObject>(enemyGraveCards);

        // Any enemy card already starting on the field counts as having been on the field this turn
        enemiesOnFieldThisTurn = new HashSet<GameObject>(enemyFieldCards);
    }

    public bool CheckWinCondition()
    {
        // 1. Enemy player health must be 0
        if (enemyPlayerHealth > 0)
        {
            Debug.Log("Win check failed: Enemy Player still has " + enemyPlayerHealth + " HP.");
            return false;
        }

        // 2. All cards must be back in the exact zones they started in at the beginning of the turn
        bool samePlayerField = initialFieldCards.SetEquals(fieldCards);
        bool samePlayerGrave = initialGraveCards.SetEquals(graveCards);
        bool samePlayerHand = initialHandCards.SetEquals(handCards);
        bool sameEnemyField = initialEnemyFieldCards.SetEquals(enemyFieldCards);
        bool sameEnemyGrave = initialEnemyGraveCards.SetEquals(enemyGraveCards);

        if (!samePlayerField || !samePlayerGrave || !samePlayerHand || !sameEnemyField || !sameEnemyGrave)
        {
            Debug.Log("Win check failed: Not all cards are back where they started at the beginning of the turn.");
            return false;
        }

        // 3. Every enemy card in the enemy graveyard must have been on the field at some point during the turn
        foreach (GameObject graveEnemy in enemyGraveCards)
        {
            if (graveEnemy != null && !enemiesOnFieldThisTurn.Contains(graveEnemy))
            {
                Debug.Log("Win check failed: " + graveEnemy.name + " is in the enemy graveyard without having been on the field this turn.");
                return false;
            }
        }

        return true;
    }

    private void UpdateResourceUI()
    {
        if (resourceText != null)
        {
            resourceText.text = "Resources: " + currentResources + " / " + maxResources;
        }
    }
    private int ApplyGenerousCarverMultiplier(int baseDamage)
    {
        if (baseDamage <= 0) return 0;

        int multiplier = 1;
        foreach (GameObject card in fieldCards)
        {
            if (card == null) continue;
            CardEffect effect = card.GetComponent<CardEffect>();
            if (effect != null && !effect.isSpell && effect.cardName.Equals("Generous Carver"))
            {
                multiplier *= 2;
            }
        }

        return baseDamage * multiplier;
    }

    private void DealDamageToEnemyPlayer(int baseDamage)
    {
        int finalDamage = ApplyGenerousCarverMultiplier(baseDamage);
        if (finalDamage <= 0) return;

        enemyPlayerHealth -= finalDamage;
        if (enemyPlayerHealth <= 0)
        {
            enemyPlayerHealth = 0;
            Debug.Log("Enemy Player defeated! You win!");
        }

        UpdateEnemyHealthUI();
        Debug.Log("Dealt " + finalDamage + " damage to Enemy Player! Remaining Enemy HP: " + enemyPlayerHealth);
    }
    // 1. AMPLIFY: Target creature you control gains +2 power
    public void BeginAmplifySelection(GameObject spellCard)
    {
        StartFriendlyCreatureSelection(spellCard, "Amplify", "Select a friendly creature to gain +2 power!");
    }

    // 2. EVANGELIZE: Double target creature's power OR pay +4 extra resources to double ALL friendly creatures
    public void BeginEvangelize(GameObject spellCard)
    {
        bool hasCreature = HasFriendlyCreatureOnField(spellCard);
        if (!hasCreature)
        {
            Debug.Log("No friendly creatures on the field for Evangelize!");
            if (spellCard != null) SendPlayerCardToGrave(spellCard);
            return;
        }

        pendingSpellCard = spellCard;

        // If player can afford the +4 kicker and has a prompt panel assigned, ask them
        if (currentResources >= 4 && evangelizePromptPanel != null)
        {
            isAwaitingPrompt = true;
            evangelizePromptPanel.SetActive(true);
            return;
        }

        // Otherwise proceed straight to single-target doubling
        StartFriendlyCreatureSelection(spellCard, "EvangelizeSingle", "Select a friendly creature to double its power!");
    }

    // Hook to UI "Yes (Pay +4)" button on evangelizePromptPanel
    public void ConfirmEvangelizeAll()
    {
        isAwaitingPrompt = false;
        if (evangelizePromptPanel != null) evangelizePromptPanel.SetActive(false);

        if (currentResources >= 4)
        {
            currentResources -= 4;
            UpdateResourceUI();

            foreach (GameObject card in fieldCards)
            {
                if (card == null || card == pendingSpellCard) continue;
                CardEffect effect = card.GetComponent<CardEffect>();
                if (effect != null && !effect.isSpell)
                {
                    effect.AddAttack(effect.attackPower);
                }
            }
            Debug.Log("Paid +4 resources! Doubled power of ALL friendly creatures!");
        }

        if (pendingSpellCard != null)
        {
            SendPlayerCardToGrave(pendingSpellCard);
            pendingSpellCard = null;
        }
    }

    // Hook to UI "No (Single Target)" button on evangelizePromptPanel
    public void DeclineEvangelizeAll()
    {
        isAwaitingPrompt = false;
        if (evangelizePromptPanel != null) evangelizePromptPanel.SetActive(false);

        StartFriendlyCreatureSelection(pendingSpellCard, "EvangelizeSingle", "Select a friendly creature to double its power!");
    }

    // 3. HEAVY STORM: Deals 3 non-combat damage to all creatures
    public void TriggerHeavyStorm(int damageAmount, GameObject spellCard)
    {
        Debug.Log("Heavy Storm deals " + damageAmount + " non-combat damage to all creatures!");

        System.Collections.Generic.List<GameObject> playerSnapshot = new System.Collections.Generic.List<GameObject>(fieldCards);
        System.Collections.Generic.List<GameObject> enemySnapshot = new System.Collections.Generic.List<GameObject>(enemyFieldCards);

        foreach (GameObject card in playerSnapshot)
        {
            if (card == null || card == spellCard) continue;
            CardEffect effect = card.GetComponent<CardEffect>();
            if (effect != null && !effect.isSpell)
            {
                effect.TakeDamage(damageAmount, false); // Non-combat damage triggers Callous Carl
            }
        }

        foreach (GameObject enemyCard in enemySnapshot)
        {
            if (enemyCard == null) continue;
            CardEffect effect = enemyCard.GetComponent<CardEffect>();
            if (effect != null && !effect.isSpell)
            {
                effect.TakeDamage(damageAmount, false);
            }
        }

        if (spellCard != null) SendPlayerCardToGrave(spellCard);
    }

    // 4. KILLING BLOW: Creature you control deals its power in non-combat damage to ANY target
    public void BeginKillingBlow(GameObject spellCard)
    {
        if (!HasFriendlyCreatureOnField(spellCard))
        {
            Debug.Log("No creature you control to deal damage with Killing Blow!");
            if (spellCard != null) SendPlayerCardToGrave(spellCard);
            return;
        }

        pendingSpellCard = spellCard;
        isSelectingKillingBlowSource = true;
        isSelectingKillingBlowTarget = false;
        killingBlowSourceCreature = null;
        Debug.Log("Killing Blow: Click a creature you control to deal its power in damage!");
    }

    private bool HasFriendlyCreatureOnField(GameObject excludeSpell)
    {
        foreach (GameObject card in fieldCards)
        {
            if (card == null || card == excludeSpell) continue;
            CardEffect effect = card.GetComponent<CardEffect>();
            if (effect != null && !effect.isSpell) return true;
        }
        return false;
    }

    private void StartFriendlyCreatureSelection(GameObject spellCard, string buffType, string promptMessage)
    {
        if (!HasFriendlyCreatureOnField(spellCard))
        {
            Debug.Log("No friendly creatures on the field to cast " + buffType + " on!");
            if (spellCard != null) SendPlayerCardToGrave(spellCard);
            return;
        }

        isSelectingBuffTarget = true;
        pendingBuffType = buffType;
        pendingSpellCard = spellCard;
        Debug.Log(promptMessage);
    }
    private System.Collections.Generic.List<GameObject> ChooseBlockers(CardEffect attacker)
    {
        System.Collections.Generic.List<GameObject> chosenBlockers = new System.Collections.Generic.List<GameObject>();
        System.Collections.Generic.List<GameObject> candidates = new System.Collections.Generic.List<GameObject>();

        foreach (GameObject enemyObj in enemyFieldCards)
        {
            if (enemyObj == null) continue;
            CardEffect candidate = enemyObj.GetComponent<CardEffect>();
            if (candidate != null && !candidate.isSpell && !candidate.hasBlockedThisTurn)
            {
                candidates.Add(enemyObj);
            }
        }

        if (candidates.Count == 0) return chosenBlockers;

        // CASE 1: Attacker does NOT have Invigorate -> 1 blocker stops 100% of face damage
        if (!attacker.hasInvigorate)
        {
            GameObject bestSingle = null;
            int bestScore = int.MinValue;

            foreach (GameObject enemyObj in candidates)
            {
                CardEffect c = enemyObj.GetComponent<CardEffect>();
                int score = 0;
                if (c.currentHealth > attacker.attackPower) score += 1000; // Survives
                if (c.attackPower >= attacker.currentHealth) score += 500; // Kills attacker
                score -= (c.attackPower + c.currentHealth);                // Otherwise sacrifice weakest

                if (score > bestScore)
                {
                    bestScore = score;
                    bestSingle = enemyObj;
                }
            }

            if (bestSingle != null) chosenBlockers.Add(bestSingle);
            return chosenBlockers;
        }

        // CASE 2: Attacker HAS Invigorate -> assign multiple blockers to absorb as much damage as possible
        // Sort candidates by highest currentHealth first so the fewest creatures absorb the most trample damage
        candidates.Sort((a, b) =>
        {
            CardEffect ea = a.GetComponent<CardEffect>();
            CardEffect eb = b.GetComponent<CardEffect>();
            return eb.currentHealth.CompareTo(ea.currentHealth);
        });

        int remainingAttackToAbsorb = attacker.attackPower;
        foreach (GameObject enemyObj in candidates)
        {
            if (remainingAttackToAbsorb <= 0) break;

            CardEffect c = enemyObj.GetComponent<CardEffect>();
            chosenBlockers.Add(enemyObj);
            remainingAttackToAbsorb -= c.currentHealth;
        }

        return chosenBlockers;
    }

    private void ResolveCreatureAttack(GameObject attacker)
    {
        CardEffect attackerEffect = attacker.GetComponent<CardEffect>();
        if (attackerEffect == null) return;

        int incomingAttack = attackerEffect.attackPower;
        attackerEffect.hasAttackedThisTurn = true;

        if (sfxSource != null && attackClip != null)
        {
            sfxSource.PlayOneShot(attackClip);
        }


        System.Collections.Generic.List<GameObject> blockers = ChooseBlockers(attackerEffect);

        if (blockers.Count > 0)
        {
            int remainingDamageToAssign = incomingAttack;
            int totalBlockerCounterDamage = 0;

            foreach (GameObject blockerObj in blockers)
            {
                if (blockerObj == null) continue;
                CardEffect blockerEffect = blockerObj.GetComponent<CardEffect>();
                if (blockerEffect == null) continue;

                blockerEffect.hasBlockedThisTurn = true;
                totalBlockerCounterDamage += blockerEffect.attackPower;

                // Assign lethal/available damage to this blocker before moving to the next blocker
                int damageToThisBlocker = Mathf.Min(remainingDamageToAssign, blockerEffect.currentHealth);
                remainingDamageToAssign -= damageToThisBlocker;

                Debug.Log(blockerEffect.cardName + " blocks " + attackerEffect.cardName + " and takes " + damageToThisBlocker + " combat damage!");
                blockerEffect.TakeDamage(damageToThisBlocker, true);
            }

            // Attacker takes combined combat damage from all blockers
            if (totalBlockerCounterDamage > 0)
            {
                attackerEffect.TakeDamage(totalBlockerCounterDamage, true);
            }

            // Any leftover damage tramples through only if Invigorate is active
            if (attackerEffect.hasInvigorate && remainingDamageToAssign > 0)
            {
                Debug.Log("Invigorate trampled through for " + remainingDamageToAssign + " base excess damage!");
                DealDamageToEnemyPlayer(remainingDamageToAssign);
            }
            else
            {
                Debug.Log(blockers.Count + " blocker(s) absorbed all damage to the Enemy Player!");
            }
        }
        else
        {
            Debug.Log(attackerEffect.cardName + " attacked Enemy Player unblocked for " + incomingAttack + " base damage!");
            DealDamageToEnemyPlayer(incomingAttack);
        }

        DeselectAttacker();
    }
    // Called automatically when Heavy Storm is brought back to the player's hand
    // Called automatically when Heavy Storm is brought back to the player's hand
    public void RecurAllEnemyCardsOnPickup()
    {
        if (enemyGraveCards.Count == 0)
        {
            Debug.Log("Heavy Storm picked up, but the enemy graveyard is empty.");
            return;
        }

        // Copy the list so we can safely remove items while looping
        System.Collections.Generic.List<GameObject> enemiesToRecur = new System.Collections.Generic.List<GameObject>(enemyGraveCards);

        foreach (GameObject enemyCard in enemiesToRecur)
        {
            if (enemyCard == null) continue;

            enemyGraveCards.Remove(enemyCard);
            enemyFieldCards.Add(enemyCard);

            enemiesOnFieldThisTurn.Add(enemyCard);
            if (recurredEnemiesThisTurn != null)
            {
                recurredEnemiesThisTurn.Add(enemyCard);
            }

            CardEffect enemyEffect = enemyCard.GetComponent<CardEffect>();
            if (enemyEffect != null)
            {
                enemyEffect.InitializeStats();
                enemyEffect.ResetHealth();
            }

            enemyCard.SetActive(true);
            if (enemyBattlefieldPosition != null)
            {
                enemyCard.transform.position = new Vector3(
                    enemyBattlefieldPosition.position.x + (enemyFieldCards.Count - 1) * enemyBattlefieldSpacing,
                    enemyBattlefieldPosition.position.y,
                    -1f - (enemyFieldCards.Count * 0.05f)
                );
            }
        }

        Debug.Log("Heavy Storm returned to hand and recurred all " + enemiesToRecur.Count + " enemy cards to the battlefield!");
    }

    public void LoadNextLevel()
    {
        SceneManager.LoadScene(nextLevel);
    }

    public void ReturnToMainMenu()
    {
        SceneManager.LoadScene("MainMenu");
    }

}
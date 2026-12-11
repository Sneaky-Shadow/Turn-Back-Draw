using Mono.Cecil.Cil;
using NUnit.Framework;
using System;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.UIElements.UxmlAttributeDescription;
using UnityEngine.EventSystems;
using TMPro;


public class CardManagerScript : MonoBehaviour
{
    public enum TurnPhase
    {
        PickupPhase,
        PlayPhase
    }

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

    void Start()
    {
        CacheCardScales(fieldCards);
        CacheCardScales(graveCards);
        CacheCardScales(enemyFieldCards);
        CacheCardScales(enemyGraveCards);

        StackGraveCards();
        UpdateEnemyHealthUI();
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
        // 1. Spell target selection (e.g., Deadly Blow)
        if (isSelectingDamageTarget)
        {
            List<GameObject> validTargetList = targetEnemyCardsOnly ? enemyFieldCards : fieldCards;

            foreach (Collider2D hit in hits)
            {
                GameObject targetCard = FindMatchingCardInList(hit.gameObject, validTargetList);
                if (targetCard != null && targetCard != pendingSpellCard)
                {
                    CardEffect targetEffect = targetCard.GetComponent<CardEffect>();
                    if (targetEffect != null)
                    {
                        targetEffect.TakeDamage(pendingDamageAmount);
                    }
                    else
                    {
                        Debug.LogWarning(targetCard.name + " has no CardEffect component attached!");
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


            Debug.Log(targetEnemyCardsOnly? "Invalid target! Click an ENEMY card on the field.": "Invalid target! Click a PLAYER card on the field.");
            return;
        }
        // 2. If a creature is selected to attack, check if the player clicked the Enemy Player
        if (selectedAttacker != null)
        {
            foreach (Collider2D hit in hits)
            {
                if (IsObjectOrChildOf(hit.gameObject, enemyPlayerObject))
                {
                    AttackEnemyPlayer(selectedAttacker);
                    return;
                }
            }
        }
        // 3. Click a creature on the player's battlefield to select/deselect it for attacking
        foreach (Collider2D hit in hits)
        {
            GameObject clickedFieldCard = FindMatchingCardInList(hit.gameObject, fieldCards);
            if (clickedFieldCard != null)
            {
                SelectAttacker(clickedFieldCard);
                return;
            }
        }
        // 4. Click a card in hand to play it onto the battlefield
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
        // If clicking a UI element (like the Enemy Player button), don't deselect the attacker before OnClick fires!
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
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
    public void ConfirmReturnEnemyCard()
    {
        if (enemyGraveCards.Count > 0)
        {
            GameObject enemyCard = enemyGraveCards[enemyGraveCards.Count - 1];
            enemyGraveCards.Remove(enemyCard);
            enemyFieldCards.Add(enemyCard);
            // Reset enemy health when returning from the graveyard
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
            Debug.Log("Returned " + enemyCard.name + "! Deadly Blow is locked to enemy cards.");
        }
        CloseEnemyReturnPrompt();
    }
    public void DeclineReturnEnemyCard()
    {
        if (pendingPromptCard != null)
        {
            pendingPromptCard.returnedEnemyOnPickup = false;
        }
        Debug.Log("Declined enemy return. Deadly Blow is locked to player cards.");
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
        CardEffect effect = cardToPlay.GetComponent<CardEffect>();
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
    private void AttackEnemyPlayer(GameObject attacker)
    {
        CardEffect effect = attacker.GetComponent<CardEffect>();
        if (effect == null) return;

        enemyPlayerHealth -= effect.attackPower;
        effect.hasAttackedThisTurn = true;

        if (enemyPlayerHealth <= 0)
        {
            enemyPlayerHealth = 0;
            Debug.Log("Enemy Player defeated! You win!");
        }

        UpdateEnemyHealthUI();
        Debug.Log(attacker.name + " attacked the Enemy Player for " + effect.attackPower + " damage! Enemy HP: " + enemyPlayerHealth);

        DeselectAttacker();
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
        if (isAwaitingPrompt || isSelectingDamageTarget)
        {
            Debug.Log("Finish your current card prompt or target selection before advancing the phase!");
            return;
        }

        if (currentPhase == TurnPhase.PickupPhase)
        {
            if (fieldCards.Count > 0)
            {
                Debug.Log("Pick up the card(s) on your field before advancing to Play Phase!");
                return;
            }

            EnterPlayPhase();
        }
        else if (currentPhase == TurnPhase.PlayPhase)
        {
            DeselectAttacker();
            ResetAllCreatureAttacks();
            currentPhase = TurnPhase.PickupPhase;
            Debug.Log("Turn ended! Returned to Pickup Phase.");
        }
    }

    private void ResetAllCreatureAttacks()
    {
        foreach (GameObject card in fieldCards)
        {
            if (card == null) continue;
            CardEffect effect = card.GetComponent<CardEffect>();
            if (effect != null)
            {
                effect.ResetTurnState();
            }
        }
    }
    // Hook your Enemy Player UI Button's OnClick() event to this method
    public void OnEnemyPlayerClicked()
    {
        Debug.Log("Enemy Player Clicked");
        if (currentPhase != TurnPhase.PlayPhase)
        {
            Debug.Log("Cannot attack: currentPhase is " + currentPhase);
            return;
        }

        if (selectedAttacker == null)
        {
            Debug.Log("Cannot attack: no creature selected!");
            return;
        }

        AttackEnemyPlayer(selectedAttacker);
    }

    private void UpdateEnemyHealthUI()
    {
        if (enemyHealthText != null)
        {
            enemyHealthText.text = "Enemy HP: " + enemyPlayerHealth;
        }
    }


}
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using CardList = System.Collections.Generic.List<UnityEngine.GameObject>;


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

    private List<GameObject> handCards = new List<GameObject>();
    private Dictionary<GameObject, Vector3> originalScales = new Dictionary<GameObject, Vector3>();
    private bool isPileOpen = false;

    [Header("Enemy Return Prompt")]
    public GameObject returnEnemyPromptPanel;      // Drag your UI confirmation Panel here
    public List<GameObject> enemyGraveCards = new List<GameObject>(); // Enemy cards eligible to return
    public List<GameObject> enemyFieldCards = new List<GameObject>(); // Enemy cards currently on battlefield
    public Transform enemyBattlefieldPosition;     // Empty GameObject where returned enemy card goes
    public float enemyBattlefieldSpacing = 2.0f;

    private bool isAwaitingPrompt = false;


    private bool isSelectingDamageTarget = false;
    private int pendingDamageAmount = 0;
    private GameObject pendingSpellCard = null;

    // Called by Deadly Blow when played
    public void BeginTargetSelection(int damageAmount, GameObject spellCard = null)
    {
        if (enemyFieldCards.Count == 0)
        {
            Debug.Log("No enemy cards on the field to target!");
            if (spellCard != null)
            {
                SendPlayerCardToGrave(spellCard);
            }
            return;
        }

        isSelectingDamageTarget = true;
        pendingDamageAmount = damageAmount;
        pendingSpellCard = spellCard;
        Debug.Log("Select an enemy card on the field to deal " + damageAmount + " damage!");
    }

    void Start()
    {
        // Cache scales for all cards so highlights reset cleanly
        CacheCardScales(fieldCards);
        CacheCardScales(graveCards);

        StackGraveCards();
    }

    void Update()
    {
        if (currentPhase == TurnPhase.PickupPhase)
        {
            HighlightFieldCards();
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
        // 1. If waiting for a target for Deadly Blow, check enemyFieldCards
        if (isSelectingDamageTarget)
        {
            foreach (Collider2D hit in hits)
            {
                GameObject targetCard = FindMatchingCardInList(hit.gameObject, enemyFieldCards);
                if (targetCard != null)
                {
                    CardEffect stats = targetCard.GetComponent<CardEffect>();
                    if (stats != null)
                    {
                        stats.TakeDamage(pendingDamageAmount);
                    }
                    else
                    {
                        Debug.LogWarning(targetCard.name + " has no CardStats component attached!");
                    }

                    // Move Deadly Blow to the player's graveyard now that the spell resolved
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

            Debug.Log("Click an enemy card on the field to deal damage.");
            return;
        }

        // 2. Normal play phase: click a card in your hand to play it
        foreach (Collider2D hit in hits)
        {
            GameObject matchedHandCard = FindMatchingCardInList(hit.gameObject, handCards);
            if (matchedHandCard != null)
            {
                PlayCardToBattlefield(matchedHandCard);
                return;
            }
        }
    }

    // Moves a defeated enemy card from enemyFieldCards back to enemyGraveCards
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

        // Keep the card visible and stack it onto the Enemy Graveyard position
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
        else
        {
            Debug.LogWarning("Enemy Grave Pile is not assigned in CardManagerScript!");
        }
    }



    public void PickFieldCard(GameObject fieldCard)
    {
        if (!fieldCards.Contains(fieldCard)) return;

        fieldCards.Remove(fieldCard);
        ClearHighlight(fieldCard);
        AddCardToHand(fieldCard);
        Debug.Log("Picked up " + fieldCard.name + " from the field!");

        // If the graveyard is empty, automatically move to Play Phase
        if (fieldCards.Count == 0 && graveCards.Count == 0)
        {
            EnterPlayPhase();
        }
        TriggerCardPickupEffect(fieldCard);
    }

    public void PickCardFromPile(GameObject chosenCard)
    {
        if (!graveCards.Contains(chosenCard)) return;

        graveCards.Remove(chosenCard);
        StackGraveCards();
        AddCardToHand(chosenCard);
        Debug.Log("Moved " + chosenCard.name + " from grave to hand!");
        TriggerCardPickupEffect(chosenCard);
        if (autoEnterPlayPhaseAfterGravePick && fieldCards.Count == 0)
        {
            EnterPlayPhase();
        }
    }

    // Call this manually via a UI "Done Picking" button or automatically after drawing
    public void EnterPlayPhase()
    {
        isPileOpen = false;
        StackGraveCards();
        currentPhase = TurnPhase.PlayPhase;
        Debug.Log("Entered Play Phase! Click a card in your hand to play it to the battlefield.");
    }

    public void PlayCardToBattlefield(GameObject cardToPlay)
    {
        if (!handCards.Contains(cardToPlay)) return;

        handCards.Remove(cardToPlay);
        fieldCards.Add(cardToPlay);

        // Position card on the battlefield
        if (battlefieldPosition != null)
        {
            cardToPlay.transform.position = new Vector3(
                battlefieldPosition.position.x + (fieldCards.Count - 1) * battlefieldSpacing,
                battlefieldPosition.position.y,
                -1f - (fieldCards.Count * 0.05f)
            );
        }

        // Re-center/re-space remaining cards in hand
        RefreshHandLayout();

        // Trigger the card's effect
        CardEffect effect = cardToPlay.GetComponent<CardEffect>();
        if (effect != null)
        {
            effect.ActivateEffect();
        }
        else
        {
            Debug.Log("Played " + cardToPlay.name + " to the battlefield (no CardEffect component attached).");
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
    private GameObject FindMatchingCardInList(GameObject hitObj, List<GameObject> list)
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

    private void TriggerCardPickupEffect(GameObject card)
    {
        CardEffect effect = card.GetComponent<CardEffect>();
        if (effect != null)
        {
            effect.OnPickup(this);
        }
    }

    // Called by CardEffect.OnPickup when "Deadly Blow" or "Killing Blow" is picked up
    public void PromptReturnEnemyCard(CardEffect sourceCard)
    {
        if (enemyGraveCards.Count == 0)
        {
            Debug.Log("No enemy cards available to return to the battlefield.");
            return;
        }

        isAwaitingPrompt = true;
        if (returnEnemyPromptPanel != null)
        {
            returnEnemyPromptPanel.SetActive(true);
        }
        else
        {
            Debug.LogWarning("ReturnEnemyPromptPanel is not assigned in Inspector!");
        }
    }

    // Hook this up to your UI "Yes" Button's OnClick()
    public void ConfirmReturnEnemyCard()
    {
        if (enemyGraveCards.Count > 0)
        {
            // Grab the top/first enemy card (or swap in a specific selection later)
            GameObject enemyCard = enemyGraveCards[enemyGraveCards.Count - 1];
            enemyGraveCards.Remove(enemyCard);
            enemyFieldCards.Add(enemyCard);

            enemyCard.SetActive(true);
            if (enemyBattlefieldPosition != null)
            {
                enemyCard.transform.position = new Vector3(
                    enemyBattlefieldPosition.position.x + (enemyFieldCards.Count - 1) * enemyBattlefieldSpacing,
                    enemyBattlefieldPosition.position.y,
                    -1f - (enemyFieldCards.Count * 0.05f)
                );
            }

            Debug.Log("Returned " + enemyCard.name + " to the enemy battlefield!");
        }

        CloseEnemyReturnPrompt();
    }

    // Hook this up to your UI "No" Button's OnClick()
    public void DeclineReturnEnemyCard()
    {
        Debug.Log("Player chose not to return an enemy card.");
        CloseEnemyReturnPrompt();
    }

    private void CloseEnemyReturnPrompt()
    {
        isAwaitingPrompt = false;
        if (returnEnemyPromptPanel != null)
        {
            returnEnemyPromptPanel.SetActive(false);
        }

        // If pickup requirements are complete, proceed to Play Phase
        if (autoEnterPlayPhaseAfterGravePick && fieldCards.Count == 0)
        {
            EnterPlayPhase();
        }
    }



    public void advancePhase()
    {
        if (currentPhase == TurnPhase.PickupPhase)
        {
            if (fieldCards.Count == 0)
            {
                EnterPlayPhase();
            }
        }
    }

    internal void ReturnAllEnemies(CardEffect cardEffect)
    {
        foreach (GameObject enemy in enemyGraveCards)
        {
            enemyGraveCards.Remove(enemy);
            enemyFieldCards.Add(enemy);

            enemy.SetActive(true);
            if (enemyBattlefieldPosition != null)
            {
                enemy.transform.position = new Vector3(
                    enemyBattlefieldPosition.position.x + (enemyFieldCards.Count - 1) * enemyBattlefieldSpacing,
                    enemyBattlefieldPosition.position.y,
                    -1f - (enemyFieldCards.Count * 0.05f)
                );
            }

            Debug.Log("Returned " + enemy.name + " to the enemy battlefield!");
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
}

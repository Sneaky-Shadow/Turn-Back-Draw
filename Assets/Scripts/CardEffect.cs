using TMPro;
using UnityEngine;

public class CardEffect : MonoBehaviour
{
    [Header("Card Identity & Type")]
    public string cardName = "Invigorate";
    public bool isSpell = true;

    [Header("Creature Stats")]
    public int resourceCost = 1;
    public int attackPower = 2;
    public int maxHealth = 5;
    public int currentHealth = 5;

    [Header("Card UI")]
    public TMP_Text costText;
    public TMP_Text attackText;
    public TMP_Text healthText;

    [HideInInspector]
    public bool returnedEnemyOnPickup = false;

    [HideInInspector]
    public bool hasAttackedThisTurn = false;

    [HideInInspector]
    public bool hasBlockedThisTurn = false;

    [HideInInspector]
    public bool hasInvigorate = false;

    void Awake()
    {
        InitializeStats();
        UpdateStatsUI();
    }

    public void InitializeStats()
    {
        if (cardName.Equals("Boris"))
        {
            isSpell = false;
            maxHealth = 2;
            currentHealth = 2;
            attackPower = 2;
        }
        else if (cardName.Equals("Callous Carl"))
        {
            isSpell = false;
            maxHealth = 5;
            currentHealth = 5;
            attackPower = 0;
        }
        else if (cardName.Equals("Ferocious Titan"))
        {
            isSpell = false;
            maxHealth = 12;
            currentHealth = 12;
            attackPower = 12;
        }
        else if (cardName.Equals("Generous Carver"))
        {
            isSpell = false;
            maxHealth = 1;
            currentHealth = 1;
            attackPower = 1;
        }
        else if (cardName.Equals("Jail Squad"))
        {
            isSpell = false;
            maxHealth = 5;
            currentHealth = 5;
            attackPower = 5;
        }
        else if (cardName.Equals("Enemy"))
        {
            isSpell = false;
            maxHealth = 2;
            currentHealth = 2;
            attackPower = 2;
        }

        UpdateStatsUI();
    }

    public void UpdateStatsUI()
    {
        if (costText != null)
        {
            costText.gameObject.SetActive(true);
            costText.text = resourceCost.ToString();
        }

        if (isSpell)
        {
            if (attackText != null) attackText.gameObject.SetActive(false);
            if (healthText != null) healthText.gameObject.SetActive(false);
            return;
        }

        if (attackText != null)
        {
            attackText.gameObject.SetActive(true);
            attackText.text = attackPower.ToString();
        }

        if (healthText != null)
        {
            healthText.gameObject.SetActive(true);
            healthText.text = currentHealth.ToString();
        }
    }

    public virtual void ActivateEffect(CardManagerScript manager)
    {
        if (cardName.Equals("Amplify"))
        {
            if (manager != null) manager.BeginAmplifySelection(gameObject);
        }
        else if (cardName.Equals("Deadly Blow"))
        {
            if (manager != null) manager.BeginTargetSelection(3, gameObject, returnedEnemyOnPickup);
        }
        else if (cardName.Equals("Evangelize"))
        {
            if (manager != null) manager.BeginEvangelize(gameObject);
        }
        else if (cardName.Equals("Heavy Storm"))
        {
            if (manager != null) manager.TriggerHeavyStorm(3, gameObject);
        }
        else if (cardName.Equals("Invigorate"))
        {
            if (manager != null) manager.BeginBuffSelection(gameObject);
        }
        else if (cardName.Equals("Killing Blow"))
        {
            if (manager != null) manager.BeginKillingBlow(gameObject);
        }
        else if (isSpell && manager != null)
        {
            manager.SendPlayerCardToGrave(gameObject);
        }
    }

    public void OnPickup(CardManagerScript manager)
    {
        returnedEnemyOnPickup = false;

        if (cardName.Equals("Deadly Blow") || cardName.Equals("Killing Blow"))
        {
            if (manager != null) manager.PromptReturnEnemyCard(this);
        }
        else if (cardName.Equals("Heavy Storm"))
        {
            if (manager != null) manager.RecurAllEnemyCardsOnPickup();
        }
    }


    // Pass isCombatDamage = false for spells/abilities (Deadly Blow, Heavy Storm, Killing Blow)
    public void TakeDamage(int amount, bool isCombatDamage = false)
    {
        if (amount <= 0) return;

        currentHealth -= amount;
        if (currentHealth < 0) currentHealth = 0;

        // Callous Carl passive: If dealt NonCombatDamage, gains power equal to the damage taken
        if (!isCombatDamage && cardName.Equals("Callous Carl") && currentHealth > 0)
        {
            AddAttack(amount);
            Debug.Log("Callous Carl took " + amount + " non-combat damage and gained +" + amount + " power! (Now " + attackPower + ")");
        }

        UpdateStatsUI();
        Debug.Log(cardName + " took " + amount + " damage! Remaining HP: " + currentHealth);

        if (currentHealth <= 0)
        {
            DefeatCard();
        }
    }

    public void AddAttack(int amount)
    {
        attackPower += amount;
        UpdateStatsUI();
    }

    public void ResetHealth()
    {
        currentHealth = maxHealth;
        UpdateStatsUI();
    }

    public void ResetTurnState()
    {
        hasAttackedThisTurn = false;
        hasBlockedThisTurn = false;
    }

    private void DefeatCard()
    {
        Debug.Log(cardName + " was defeated!");

        CardManagerScript manager = FindFirstObjectByType<CardManagerScript>();
        if (manager != null)
        {
            manager.HandleDefeatedCard(gameObject);
        }
        else
        {
            gameObject.SetActive(false);
        }
    }
}

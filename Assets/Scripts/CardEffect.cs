using TMPro;
using UnityEngine;

public class CardEffect : MonoBehaviour
{
    [Header("Card Identity & Type")]
    public string cardName = "Invigorate";
    public bool isSpell = true; // Check for spells; uncheck for creatures

    [Header("Creature Stats")]
    public int attackPower = 2;
    public int maxHealth = 5;
    public int currentHealth = 5;

    [Header("Card UI")]
    public TMP_Text attackText;
    public TMP_Text healthText;

    [HideInInspector]
    public bool returnedEnemyOnPickup = false;

    [HideInInspector]
    public bool hasAttackedThisTurn = false;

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
        if (isSpell)
        {
            // Hide attack/health numbers on spell cards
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
        if (cardName.Equals("Deadly Blow"))
        {
            if (manager != null)
            {
                manager.BeginTargetSelection(3, gameObject, returnedEnemyOnPickup);
            }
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
            if (manager != null)
            {
                manager.PromptReturnEnemyCard(this);
            }
        }
    }

    public void TakeDamage(int amount)
    {
        currentHealth -= amount;
        if (currentHealth < 0) currentHealth = 0;

        UpdateStatsUI();
        Debug.Log(cardName + " took " + amount + " damage! Remaining HP: " + currentHealth);

        if (currentHealth <= 0)
        {
            DefeatCard();
        }
    }

    public void ResetHealth()
    {
        currentHealth = maxHealth;
        UpdateStatsUI();
    }

    public void ResetTurnState()
    {
        hasAttackedThisTurn = false;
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

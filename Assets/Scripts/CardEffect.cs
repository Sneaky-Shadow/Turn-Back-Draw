using UnityEngine;

public class CardEffect : MonoBehaviour
{
    public string cardName = "Invigorate";
    private int cardHealth = 2;
    private int cardAttack = 2;
    public bool isSpell;

    public virtual void ActivateEffect()
    {
        CardManagerScript manager = FindFirstObjectByType<CardManagerScript>();
        if (cardName.Equals("Amplify"))
        {

        }else if (cardName.Equals("Boris"))
        {
            cardHealth = 2;
            cardAttack = 2;
        } else if (cardName.Equals("Callous Carl"))
        {
            cardHealth = 5;
            cardAttack = 0;
        }else if (cardName.Equals("Deadly Blow"))
        {
            if (manager != null)
            {
                manager.BeginTargetSelection(3, gameObject);
            }
        }
        else if (cardName.Equals("Evangelize"))
        {

        }else if (cardName.Equals("Ferocious Titan"))
        {
            cardHealth = 12;
            cardAttack = 12;
        }else if (cardName.Equals("Generous Carver"))
        {
            cardHealth = 1;
            cardAttack = 1;
        }else if (cardName.Equals("Heavy Storm"))
        {

        }else if (cardName.Equals("Invigorate"))
        {

        }else if (cardName.Equals("Jail Squad"))
        {
            cardHealth = 5;
            cardAttack = 5;
        }else if (cardName.Equals("Killing Blow"))
        {

        }else if (cardName.Equals("Enemy"))
        {
            cardHealth = 2;
            cardAttack = 2;
        }
        else
        {
            if (isSpell && manager != null)
            {
                manager.SendPlayerCardToGrave(gameObject);
            }
        }
    }

    public void TakeDamage(int amount)
    {
        cardHealth -= amount;
        Debug.Log(gameObject.name + " took " + amount + " damage! Remaining HP: " + cardHealth);

        if (cardHealth <= 0 )
        {
            DefeatCard();
        }
    }

    private void DefeatCard()
    {
        CardManagerScript manager = FindFirstObjectByType<CardManagerScript>();
        Debug.Log(gameObject.name + " was defeated!");
        // Notify CardManagerScript if you want it moved to enemyGraveCards
        if (manager != null)
        {
            manager.SendEnemyCardToGrave(gameObject);
        }
    }

public void OnPickup(CardManagerScript manager)
    {

        if (cardName.Equals("Deadly Blow") || cardName.Equals("Killing Blow"))
        {
            if (manager != null)
            {
                manager.PromptReturnEnemyCard(this);
            }
        }else if (cardName.Equals("Heavy Storm"))
        {
            manager.ReturnAllEnemies(this);
        }
    }
}

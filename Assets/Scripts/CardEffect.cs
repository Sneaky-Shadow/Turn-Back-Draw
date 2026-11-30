using UnityEngine;

public class CardEffect : MonoBehaviour
{
    public string cardName = "Invigorate";
    private int cardHealth = 0;
    private int cardAttack = 0;

    public virtual void ActivateEffect()
    {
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

        }else if (cardName.Equals("Evangelize"))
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

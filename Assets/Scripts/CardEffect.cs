using UnityEngine;

public class CardEffect : MonoBehaviour
{
    public string cardName = "Invigorate";

    public virtual void ActivateEffect()
    {
        Debug.Log(cardName + " was played to the battlefield! Effect activated.");
    }

    public void OnPickup(CardManagerScript manager)
    {
        if (cardName.Equals("Deadly Blow") || cardName.Equals("Killing Blow"))
        {
            if (manager != null)
            {
                manager.PromptReturnEnemyCard(this);
            }
        }
    }
}

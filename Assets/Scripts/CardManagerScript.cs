using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class CardManagerScript : MonoBehaviour
{
    [Header("Pile & Hand Setup")]
    public GameObject playerGravePile;
    public List<GameObject> graveCards = new List<GameObject>();
    public Transform pileDisplayPosition; // Optional: leave empty to center on screen
    public Transform handPosition;

    [Header("Layout Settings")]
    public float maxDisplayWidth = 10f; // Keeps spread cards inside the camera view
    public float idealDisplaySpacing = 2.0f;
    public float handSpacing = 1.5f;

    private List<GameObject> handCards = new List<GameObject>();
    private bool isPileOpen = false;

    void Start()
    {
        // Keep the pile visible and stacked neatly on the graveyard at the start
        StackGraveCards();
    }

    void Update()
    {
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            CheckForClick();
        }
    }

    private void CheckForClick()
    {
        if (Camera.main == null) return;

        Vector2 mouseScreenPos = Mouse.current.position.ReadValue();
        Vector2 worldPoint = Camera.main.ScreenToWorldPoint(mouseScreenPos);
        Collider2D[] hits = Physics2D.OverlapPointAll(worldPoint);

        // If the pile is currently open, either pick a clicked card or close the pile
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

            // Clicked outside the displayed cards (empty space, board, or grave pile) -> close the spread
            StackGraveCards();
            return;
        }

        // If the pile is closed, open it when clicking the Player Grave pile or top stacked card
        foreach (Collider2D hit in hits)
        {
            GameObject hitObj = hit.gameObject;
            if (IsObjectOrChildOf(hitObj, playerGravePile) || FindMatchingCardInList(hitObj, graveCards) != null)
            {
                ShowGraveCards();
                return;
            }
        }
    }


    public void TogglePileDisplay()
    {
        if (isPileOpen)
        {
            StackGraveCards();
        }
        else
        {
            ShowGraveCards();
        }
    }

    // Stacks cards neatly on top of the Player Grave so the pile stays visible
    public void StackGraveCards()
    {
        isPileOpen = false;
        Vector3 stackPos = playerGravePile != null ? playerGravePile.transform.position : Vector3.zero;

        for (int i = 0; i < graveCards.Count; i++)
        {
            GameObject card = graveCards[i];
            if (card == null) continue;

            card.SetActive(true);
            // Slight Z offset so the top card renders cleanly on top of the pile
            card.transform.position = new Vector3(stackPos.x, stackPos.y, stackPos.z - (i + 1) * 0.05f);
        }
    }

    // Centers the spread inside the camera view so cards never go off-screen
    public void ShowGraveCards()
    {
        if (graveCards.Count == 0)
        {
            Debug.Log("Grave pile is empty!");
            return;
        }

        isPileOpen = true;

        // Use pileDisplayPosition if assigned, otherwise default to the center of the Main Camera
        Vector3 centerPos = pileDisplayPosition != null
            ? pileDisplayPosition.position
            : new Vector3(Camera.main.transform.position.x, Camera.main.transform.position.y, 0f);

        // Automatically shrink spacing if there are many cards so they stay inside maxDisplayWidth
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

    public void PickCardFromPile(GameObject chosenCard)
    {
        if (!graveCards.Contains(chosenCard)) return;

        graveCards.Remove(chosenCard);
        handCards.Add(chosenCard);

        // Re-stack the remaining grave cards back onto the graveyard
        StackGraveCards();

        // Move the chosen card to the hand position
        chosenCard.SetActive(true);
        if (handPosition != null)
        {
            chosenCard.transform.position = new Vector3(
                handPosition.position.x + (handCards.Count - 1) * handSpacing,
                handPosition.position.y,
                -2f - (handCards.Count * 0.05f)
            );
        }

        Debug.Log("Moved " + chosenCard.name + " to hand!");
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
}

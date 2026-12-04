using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TriplePick;
using UnityEngine;
using UnityEngine.UI;

public class Powerup_Gamewin : MonoBehaviour


{
    [SerializeField]
    GameObject ItemsParent;
  
   public List<GameObject> RemainingItems = new List<GameObject>();
   public Queue<List<GameObject>> SpriteQueue =
    new Queue<List<GameObject>>();

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    public void UseBombPowerUp()
    {
        RemainingItems.Clear();
        SpriteQueue.Clear();

        for (int i = 0; i < ItemsParent.transform.childCount; i++)
        {
            RemainingItems.Add(ItemsParent.transform.GetChild(i).gameObject);
        }


        var spriteGroups = RemainingItems
       .Select(item => new
       {
           Item = item,
           Sprite = item.transform.GetChild(0).GetComponent<Image>()?.sprite
       })
       .Where(x => x.Sprite != null)
       .GroupBy(x => x.Sprite);

        List<List<GameObject>> allGroups = new List<List<GameObject>>();

        foreach (var group in spriteGroups)
        {
            List<GameObject> items = group.Select(x => x.Item).ToList();

            // Maximum 3 objects in each list
            for (int i = 0; i < items.Count; i += 3)
            {
                List<GameObject> batch = items
                    .Skip(i)
                    .Take(3)
                    .ToList();

                allGroups.Add(batch);
            }
        }

        // Process lists with fewer elements first
        allGroups = allGroups
            .OrderBy(group => group.Count)
            .ToList();

        
        foreach (var group in allGroups)
        {
            SpriteQueue.Enqueue(group);
        }

        if (bombCoroutine != null)
            StopCoroutine(bombCoroutine);

        bombCoroutine = StartCoroutine(ProcessGroupsWithDelay());
    }
    [SerializeField] private float groupDelay = 5f;

    private Coroutine bombCoroutine;

    private IEnumerator ProcessGroupsWithDelay()
    {
        while (SpriteQueue.Count > 0)
        {
           
            List<GameObject> currentGroup = SpriteQueue.Dequeue();

            Debug.Log("Processing group: " + currentGroup.Count);

            foreach (GameObject item in currentGroup)
            {
                if (item != null)
                {
                    item.GetComponent<ItemView>().Clicked();
                }
            }

           
            yield return new WaitForSeconds(groupDelay);
        }

    bombCoroutine = null;
    }



    // Update is called once per frame
    void Update()
    {
        
    }
}

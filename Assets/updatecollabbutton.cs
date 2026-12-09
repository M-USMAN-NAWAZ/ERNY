using UnityEngine;

public class updatecollabbutton : MonoBehaviour
{
    public GameObject[] buttons, panels;
    public int check = 0;

    public void buttonno(int num)
    {
        check = num;
        ExpandOnClick.CloseOtherSections(buttons, num, section => section.updatecardshrunkcard());
    }
}

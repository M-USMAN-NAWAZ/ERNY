using UnityEngine;

public class evntcollabbbutton : MonoBehaviour
{
    public GameObject[] buttons, panels;
    public int check = 0;

    public void buttonno(int num)
    {
        check = num;
        ExpandOnClick.CloseOtherSections(buttons, num, section => section.eventcaardshrunkcard());
    }
}

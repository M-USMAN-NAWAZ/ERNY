using UnityEngine;

public class collabbutton : MonoBehaviour
{
    public GameObject[] buttons, panels;
    public int check = 0;
    public static int checknumber;

    public void buttonno(int num)
    {
        check = num;
        ExpandOnClick.CloseOtherSections(buttons, num, section => section.mygoalshrunkaddcard());
    }
}

using UnityEngine;

/// <summary>
/// Tampilan uang sederhana di pojok layar sampai sistem UI penuh dibuat.
/// </summary>
public class MoneyHUD : MonoBehaviour
{
    private GUIStyle _style;

    private void OnGUI()
    {
        _style ??= new GUIStyle(GUI.skin.label)
        {
            fontSize = 22,
            fontStyle = FontStyle.Bold,
        };
        _style.normal.textColor = Color.white;

        GUI.Label(new Rect(16f, 12f, 300f, 40f), $"Uang: {Wallet.Money}", _style);
    }
}

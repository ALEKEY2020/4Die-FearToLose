using UnityEngine;

[System.Serializable]
public class PlayerState
{
    public string playerName = "Jugador 1";
    public float maxHP = 100f;
    public float currentHP = 100f;

    // Estados de mutilación permanente (Sección 4.3 y 8.5 del GDD)
    public bool hasHandInjury = false;     // Mutilación de mano
    public bool hasLegNecrosis = false;    // Necrosis de pierna (speed *= 0.75f)
    public bool hasTunnelVision = false;   // Trauma ocular (viñeta 40%)
    public bool isEliminated = false;

    public void TakeDamage(float amount)
    {
        if (isEliminated) return;

        currentHP = Mathf.Max(0f, currentHP - amount);
        if (currentHP <= 0f)
        {
            isEliminated = true;
        }
    }
}
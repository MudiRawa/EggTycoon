using System;
using UnityEngine;

/// <summary>
/// Uang pemain: satu-satunya resource global di game ini.
/// </summary>
public static class Wallet
{
    public static int Money { get; private set; }

    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        Money = 0;
        Changed = null;
    }

    public static void Add(int amount)
    {
        if (amount == 0) return;

        Money += amount;
        Changed?.Invoke();
    }
}

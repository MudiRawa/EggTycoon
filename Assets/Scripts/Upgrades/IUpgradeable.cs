/// <summary>
/// Stasiun yang dapat di-upgrade lewat <see cref="UpgradeZone"/>.
/// </summary>
public interface IUpgradeable
{
    /// <summary>Level saat ini; 1 berarti kondisi awal.</summary>
    int Level { get; }

    /// <summary>Masih ada level berikutnya yang bisa dibeli.</summary>
    bool CanUpgrade { get; }

    /// <summary>Uang yang dibutuhkan untuk upgrade berikutnya.</summary>
    int NextUpgradeCost { get; }

    /// <summary>Menaikkan level dan menerapkan efeknya ke stasiun.</summary>
    void ApplyUpgrade();
}

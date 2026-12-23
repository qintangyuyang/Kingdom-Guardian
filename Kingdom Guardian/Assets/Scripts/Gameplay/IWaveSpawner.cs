namespace KingdomGuardian.Gameplay
{
    /// <summary>
    /// 波次刷怪接口。当前版本不生成实际怪物，后续刷怪器实现此接口后可直接接入。
    /// </summary>
    public interface IWaveSpawner
    {
        void SpawnWave(int waveNumber);
        void ClearWave(int waveNumber);
    }
}

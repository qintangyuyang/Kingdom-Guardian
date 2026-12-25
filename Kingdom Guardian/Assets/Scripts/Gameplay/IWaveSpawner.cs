namespace KingdomGuardian.Gameplay
{
    /// <summary>
    /// 战斗开始时生成本波敌兵，战斗计时结束时由刷怪器处理收尾。
    /// </summary>
    public interface IWaveSpawner
    {
        int WaveCount { get; }
        void SpawnWave(int waveNumber);
        void ClearWave(int waveNumber);
    }
}

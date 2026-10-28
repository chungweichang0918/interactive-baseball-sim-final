namespace BaseballMidterm.Services;

public sealed class PitchSimulator
{
    private readonly Random random;
    public PitchSimulator(Random? random = null) => this.random = random ?? new Random();

    public PlayEvent Pitch(bool swing, int skill)
    {
        if (!swing) return random.NextDouble() < 0.4 ? PlayEvent.Ball : PlayEvent.Strike;
        double roll = random.NextDouble();
        // 能力提高時，安打區間增加；這是教學用機率，並非真實球員模型。
        double hitChance = 0.15 + skill * 0.003;
        if (roll < hitChance)
        {
            double hit = random.NextDouble();
            return hit < 0.65 ? PlayEvent.Single : hit < 0.87 ? PlayEvent.Double
                : hit < 0.92 ? PlayEvent.Triple : PlayEvent.HomeRun;
        }
        double remaining = (roll - hitChance) / (1 - hitChance);
        return remaining < 0.35 ? PlayEvent.Strike : remaining < 0.55 ? PlayEvent.Foul
            : remaining < 0.8 ? PlayEvent.GroundOut : PlayEvent.FlyOut;
    }
}

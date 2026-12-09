namespace DutySetter.Engine.Fairness;

public readonly record struct ObjectiveValue(long Required, decimal Fairness, int Recommended, decimal Residual) : IComparable<ObjectiveValue>
{
    public int CompareTo(ObjectiveValue other)
    {
        int n = Required.CompareTo(other.Required); if (n != 0) return n;
        n = Fairness.CompareTo(other.Fairness); if (n != 0) return n;
        n = Recommended.CompareTo(other.Recommended); return n != 0 ? n : Residual.CompareTo(other.Residual);
    }
}

public static class Objective
{
    public static ObjectiveValue Calculate(RosterView roster, EvaluationContext ctx) => new ObjectiveState(roster, ctx).Value;
}

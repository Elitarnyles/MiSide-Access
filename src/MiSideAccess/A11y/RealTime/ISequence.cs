using UnityEngine;

namespace MiSideAccess.A11y.RealTime;

public sealed class SeqThreat
{
    public string Key;
    public string Label;
    public Vector3 Feet, Head, Chest;
    public Vector3 Forward;
    public GameObject Body;
}

public struct SeqMarker
{
    public bool Shown;
    public Vector3 Target;
    public int Index;
}

public interface ISequence
{
    string Id { get; }

    bool Active { get; }

    bool Armed => false;

    void Tick();

    bool Failing { get; }

    SeqMarker Marker { get; }

    bool MarkerPath(Vector3 from, List<Vector3> corners);

    bool TakeArrival();

    IReadOnlyList<SeqThreat> Threats { get; }

    bool TakeSeen();

    bool SeenNow { get; }

    bool TakeFailure(out string sentence, out string why);

    bool TakeExit();

    float Clock { get; }

    string Activities();

    string MarkerLabel { get; }
}

public sealed class GuideLayout
{
    public GuideBox Hide1, Hide2, Hide3, Exit, Sit, Stand, Start;
    public float Switch1, Switch2, StandFrom, KillAt;
    public float MinX, MaxX, MinZ, MaxZ;
    public float MinY, MaxY;
    public float ExitMinY;
}

public interface IGuidedSequence
{
    GuideLayout Layout { get; }

    IGuideForecast Forecast { get; }

    bool TimelineRunning { get; }

    bool AwaitingStart { get; }

    float GraceLeft { get; }

    int GamePhase { get; }

    int GamePosture { get; }

    void LiveZones(List<GuideBox> list);

    void StaticZones(List<GuideBox> list);

    GuideBox ForecastZone(float t, int zone);
}

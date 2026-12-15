using MiSideAccess.Localization;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes;

public sealed class RoomInfo
{
    public string Key;
    public string Nominative;
    public string Genitive;
    public string Instrumental;
}

public sealed class WorldText
{
    public string Key;
    public string Prefix;
    public string Text;
    public Vector3 Position;
    public GameObject Go;
    public float StableSeconds;
    public float ReadDistance = 8f;
    public bool ReadOnAppear;
    public bool ReadDuringAnimation;
    public Func<bool> CustomVisible;
    public bool Chatter;
}

public sealed class FurnitureDef
{
    public string Id;
    public string Room;
    public string Path;
    public string[] Parts = Array.Empty<string>();
    public string Name;
    public string Short;
    public string Describe;
    public Vector3? Min, Max;

    public TextRef NameRef, ShortRef, DescribeRef;

    public string SpokenName => Lang.Text(NameRef, Name);
    public string SpokenShort => Lang.Text(ShortRef, Short);
    public string SpokenDescribe => Lang.Text(DescribeRef, Describe);

    public FurnitureDef Texts(string table)
    {
        NameRef = Keyed(NameRef, Name, table, ".name");
        ShortRef = Keyed(ShortRef, Short, table, ".short");
        DescribeRef = Keyed(DescribeRef, Describe, table, ".desc");
        return this;
    }

    public FurnitureDef NameFrom(TextRef r)
    {
        if (r != null && string.Equals(r.Polish, Name, StringComparison.Ordinal)) NameRef = r;
        return this;
    }

    private TextRef Keyed(TextRef have, string text, string table, string suffix)
    {
        if (text == null) return null;
        if (have != null && string.Equals(have.Polish, text, StringComparison.Ordinal)) return have;
        return Lang.Inline(table, Id + suffix, text);
    }

    public string[] YieldTo = Array.Empty<string>();

    public bool NeedsSight;

    public bool KeepListed;

#if FULL
    public Action<bool> OnUse;

    public Func<string> DescribeLive;
#endif
}

public sealed class CharacterDef
{
    public string Key;
    public string Name { get => NameOf?.Invoke(); set => NameOf = () => value; }
    public Func<string> NameOf;
    public Func<bool> Present;
    public Func<Vector3?> Feet;
    public Func<GameObject> Body;
    public Func<string> Activity;
    public string NoTalk => NoTalkOf?.Invoke();
    public Func<string> NoTalkOf;
    public Func<int?> Face;
}

public interface IPuzzle
{
    string Id { get; }
    bool Active { get; }
    IReadOnlyList<(string Key, string State)> Snapshot();
    List<string> Diff(IReadOnlyList<(string Key, string State)> before, IReadOnlyList<(string Key, string State)> after);
    string Describe();
}

public interface ISceneProfile
{
    int BuildIndex { get; }

    bool HasWalking { get; }

    void Reset();

    string RoomOf(Vector3 p);

    RoomInfo Room(string key);

    IReadOnlyList<DoorDef> Doors { get; }

    string InteractiveName(string colliderPath, string componentPath);

    void AddTargets(List<Target> list);

    string DescribeExtra(Target t);

    void CollectWorldTexts(List<WorldText> list);

    IReadOnlyList<IPuzzle> Puzzles { get; }

    void TickBeats();

    void CarryOverBeats() { }

    string ItemName(string itemObjectName);

    string Plural(string itemName, int n);

    string DoorLabel(DoorDef door, string fromRoom);

    int CoverageCut();

    bool IsEventZone(Collider c);

    IReadOnlyList<FurnitureDef> Furniture { get; }

    IReadOnlyList<(string Path, string Room)> FurnitureRoots { get; }

    GameObject FindObject(string path);

    IReadOnlyList<CharacterDef> Characters => Array.Empty<CharacterDef>();

    bool HoldOverride(out string reasonKey, out string sentence)
    {
        reasonKey = null;
        sentence = null;
        return false;
    }

    Target CharacterUse(Target t) => null;

    bool IsBookkeepingZone(Collider c) => false;

    string WhereOverride(string room) => null;

    string F1Override() => null;

    string Untranslated(string text) => null;

    string UntranslatedSpeech(string text) => Untranslated(text);

    string HintNote(Il2Cpp.Interface_KeyHint_Key h) => null;

    bool OwnsKeyHint(Il2Cpp.Interface_KeyHint_Key h) => false;

    bool SuppressReaction(out string reason)
    {
        reason = null;
        return false;
    }

    bool CrossStopsAtWall(DoorDef door, string toRoom, out string sentence)
    {
        sentence = null;
        return false;
    }

    string LockedHintNote => null;

    IReadOnlyList<Gameplay.IMinigame> Minigames => Array.Empty<Gameplay.IMinigame>();

    bool Dark => false;

    string F1Extra() => null;

    string F1Lead() => null;

    bool ThingVisible(Target t) => true;

    string HeardOnly(Il2Cpp.Dialogue_3DText d, int index, string line) => null;

    string HandItemName(string objectName) => null;

    bool FollowCharacter(Target t) => false;

    string DoorRefusal(DoorDef door, bool locked) => null;

    (float Min, float Max)? CharacterApproach(Target t) => null;

    string SpeakerLabel(int theme) => null;

    bool MultiLevelFloors => false;

    IReadOnlyList<A11y.RealTime.ISequence> Sequences => Array.Empty<A11y.RealTime.ISequence>();

    float SightRange(string room) => 0f;

    bool LimitedGuidance(string room) => false;

    string NoMarch(Target t) => null;

    bool TrackTarget(Target t) => false;

    bool SeeThrough(Collider c) => false;

    Vector3? CharacterFront(Target t) => null;

    GameWayGoal GameWay(string room) => null;

    A11y.RealTime.IHerdSequence Herding => null;

#if FULL

    A11y.RealTime.IEscapeSequence Escape => null;

    IReadOnlyList<Walk.NoReturnPoint> NoReturnPoints => Array.Empty<Walk.NoReturnPoint>();

    bool HintOptional(Il2Cpp.Interface_KeyHint_Key h) => false;

    float? ReachFor(Target t) => null;

    string PauseExitNote => null;

    bool QuietModeSentences => false;

    bool SkipWalkIntro => false;

    bool MuteRoomNames => false;

    bool BeyondOnMenuEntry(int entryLevel) => false;

    A11y.RealTime.IGazeSequence Gaze => null;

    bool MarchGuard(Target t, out string sentence) { sentence = null; return false; }

    bool AskStepAside(string who, Vector3 at) => false;

    bool BackgroundLine(Il2Cpp.Dialogue_3DText d) => false;

    string UseRefusal(Target t) => null;

    bool KeepFrozen(GameObject go) => false;

    string AfterRangeText => null;

    string LinePrefix(Il2Cpp.Dialogue_3DText d, int index) => null;

    string SpokenLine(int theme, string say, int index) => null;

    string SilentSaveText => null;

    bool SilentSaveDeferred => false;
#endif
}

#if FULL
using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Scenes.House;
using MiSideAccess.Walk;
using UnityEngine;

namespace MiSideAccess.Scenes.Location18;

internal sealed class Location18Profile : ISceneProfile
{
    public int BuildIndex => SceneKind.ThirteenthLocationIndex;
    public bool HasWalking => true;

    internal readonly SceneObjects O = new();
    internal readonly Location18Novella Novel;
    private readonly Gameplay.IMinigame[] _minigames;

    private static string S(string key) => Location18Strings.Get(key);

    public Location18Profile()
    {
        Novel = new Location18Novella(this);
        _minigames = new Gameplay.IMinigame[] { Novel };
    }

    public void Reset()
    {
        O.Reset();
        Novel.Reset();
        _playerLogged = false;
    }

    public string RoomOf(Vector3 p) => "obraz";

    public RoomInfo Room(string key) => key == "obraz" ? HouseCommon.Forms(key, S("room.obraz")) : null;

    public IReadOnlyList<DoorDef> Doors => Array.Empty<DoorDef>();

    public string InteractiveName(string colliderPath, string componentPath) => null;

    public void AddTargets(List<Target> list) { list.Clear(); }

    public string DescribeExtra(Target t) => null;

    public void CollectWorldTexts(List<WorldText> list) { }

    public IReadOnlyList<IPuzzle> Puzzles => Array.Empty<IPuzzle>();

    private bool _playerLogged;

    public void TickBeats()
    {
        if (_playerLogged) return;
        _playerLogged = true;
        ModLog.Line("L18-PLAYER", $"obiekt gracza aktywny: {WorldRefs.PlayerActive}; PlayerMove {(WorldRefs.PlayerMove != null ? "jest" : "brak")}; kamera główna {(SafeMainCamera() ?? "brak")}");
    }

    private static string SafeMainCamera()
    {
        try { var c = Camera.main; return c != null ? "jest" : null; } catch { return null; }
    }

    public string ItemName(string itemObjectName) => itemObjectName;

    public string Plural(string itemName, int n) => null;

    public string DoorLabel(DoorDef door, string fromRoom) => null;

    public int CoverageCut() => 0;

    public bool IsEventZone(Collider c) => false;

    public IReadOnlyList<FurnitureDef> Furniture => Array.Empty<FurnitureDef>();

    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => Array.Empty<(string, string)>();

    public GameObject FindObject(string path) => O.Go(path);

    public IReadOnlyList<Gameplay.IMinigame> Minigames => _minigames;

    public bool HoldOverride(out string reasonKey, out string sentence)
    {
        reasonKey = null;
        sentence = null;
        if (!Novel.Active) return false;
        reasonKey = "gate.minigame";
        sentence = Novel.HoldSentence;
        return true;
    }

    public bool SuppressReaction(out string reason)
    {
        reason = "nowela";
        return true;
    }

    public bool QuietModeSentences => true;

    public string WhereOverride(string room) => S("where");

    public string F1Override() => Novel.Describe();

    public string SpeakerLabel(int theme) => theme == 0 ? S("lbl.mita3d") : null;

    public string PauseExitNote => S("pause");

    public bool BeyondOnMenuEntry(int entryLevel) => false;
}
#endif

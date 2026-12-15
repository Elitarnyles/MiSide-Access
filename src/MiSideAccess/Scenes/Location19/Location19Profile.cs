#if FULL
using Il2Cpp;
using MiSideAccess.Diagnostics;
using MiSideAccess.Game;
using MiSideAccess.Scenes.House;
using MiSideAccess.Story;
using MiSideAccess.UI;
using MiSideAccess.Walk;
using UnityEngine;
using UnityEngine.UI;

namespace MiSideAccess.Scenes.Location19;

internal sealed partial class Location19Profile : ISceneProfile
{
    public int BuildIndex => SceneKind.FourteenthLocationIndex;
    public bool HasWalking => true;

    internal readonly SceneObjects O = new();
    private readonly List<DoorDef> _doors;
    internal readonly DoorDef DoorMainBedroom, DoorBedroomToilet, DoorKitchenMain;
    private readonly List<CharacterDef> _characters;
    internal readonly Location19Glitch Glitch;
    private readonly Gameplay.IMinigame[] _minigames;

    internal static string S(string key) => Location19Strings.Get(key);
    internal static string F(string key, params object[] a) => Location19Strings.F(key, a);
    private static float Now => Time.realtimeSinceStartup;

    internal const int GirlTheme = 12;

    internal const int NameIntroLine = 43, NameOnlyLine = 134;

    public Location19Profile()
    {
        var d = HouseCommon.CreateDoors();
        DoorMainBedroom = d.MainBedroom;
        DoorBedroomToilet = d.BedroomToilet;
        DoorKitchenMain = d.KitchenMain;
        _doors = new List<DoorDef> { DoorMainBedroom, DoorBedroomToilet, DoorKitchenMain };
        _characters = new List<CharacterDef>
        {
            new CharacterDef
            {
                Key = "postac21",
                NameOf = () => S("t.girl"),
                Present = () => Body() != null && !GirlHidden,
                Feet = () => { var b = Body(); try { return b != null ? b.transform.position : (Vector3?)null; } catch { return null; } },
                Body = Body,
                Activity = Activity,
                NoTalkOf = () => S("a.no_talk"),
                Face = Face,
            },
        };
        Glitch = new Location19Glitch(this);
        _minigames = new Gameplay.IMinigame[] { Glitch };
        Dialogue3DReader.LineShown += OnLine;
    }

    public void Reset()
    {
        O.Reset();
        _addonOff = false;
        _addonComm = IntPtr.Zero;
        _loc = null; _comm = null; _life = null; _changer = null;
        _compAt = float.NegativeInfinity;
        _q2 = null; _q2At = float.NegativeInfinity;
        _anims.Clear(); _animsAt = float.NegativeInfinity;
        _named = false; _name = null;
        _talkThing = null;
        _bgFar.Clear(); _bgClose.Clear(); _bgAt = float.NegativeInfinity;
        _addon.Clear(); _addonAt = float.NegativeInfinity;
        _gazeWait = 0;
        FindsReset();
        _faceDiag = _faceHid = false;
        if (_characters.Count > 0) _characters[0].NameOf = () => S("t.girl");
        Lines.Clear();
        _step = 1;
        BeatsReset();
        FinaleReset();
        Glitch.Reset();
    }

    private Il2Cpp.Location19 _loc;
    private Location34_Communication _comm;
    private MitaLifeEmotion _life;
    private DialogueChanger _changer;
    private float _compAt = float.NegativeInfinity;

    private void FindComponents()
    {
        bool need = _loc == null || !WorldRefs.Alive(_loc) || _comm == null || !WorldRefs.Alive(_comm) || _life == null || !WorldRefs.Alive(_life) || _changer == null || !WorldRefs.Alive(_changer);
        if (!need || Now - _compAt < 1f) return;
        _compAt = Now;
        try { var w = WorldRefs.World; if (w != null && (_loc == null || !WorldRefs.Alive(_loc))) _loc = w.GetComponent<Il2Cpp.Location19>(); } catch { }
        if (_comm == null || !WorldRefs.Alive(_comm))
        {
            try { _comm = _loc?.communication; } catch { }
            if (_comm == null) _comm = FindIn<Location34_Communication>();
        }
        if (_life == null || !WorldRefs.Alive(_life)) _life = FindIn<MitaLifeEmotion>();
        if (_changer == null || !WorldRefs.Alive(_changer)) _changer = FindIn<DialogueChanger>();
    }

    private static T FindIn<T>() where T : Component
    {
        try
        {
            foreach (var c in Resources.FindObjectsOfTypeAll<T>())
                if (c != null && SceneKind.InLocation(c.gameObject) && c.gameObject.scene.buildIndex >= 0) return c;
        }
        catch { }
        return null;
    }

    internal Il2Cpp.Location19 Loc { get { FindComponents(); return _loc; } }
    internal Location34_Communication Comm { get { FindComponents(); return _comm; } }
    internal MitaLifeEmotion Life { get { FindComponents(); return _life; } }
    internal DialogueChanger Changer { get { FindComponents(); return _changer; } }

    internal bool Talking
    {
        get
        {
            EnsureAddonPatch();
            var c = Comm;
            try { return c != null && c.gameObject.activeInHierarchy && (c.interactiveNow || (_addonOff && _addonComm == c.Pointer)); } catch { return false; }
        }
    }

    private static bool _addonPatched, _addonOff;
    private static IntPtr _addonComm;

    private static void EnsureAddonPatch()
    {
        if (_addonPatched) return;
        var h = Gameplay.HandInputBridge.Harmony;
        if (h == null) return;
        _addonPatched = true;
        try
        {
            h.Patch(typeof(Location34_Communication).GetMethod(nameof(Location34_Communication.ActivationAddon)),
                postfix: new HarmonyLib.HarmonyMethod(typeof(Location19Profile).GetMethod(nameof(AddonPost), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            h.Patch(typeof(Location34_Communication).GetMethod(nameof(Location34_Communication.StopAddon)),
                postfix: new HarmonyLib.HarmonyMethod(typeof(Location19Profile).GetMethod(nameof(StopPost), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            ModLog.Line("L19-TALK", "postfiksy na ActivationAddon i StopAddon: stan rzeczy w domu z gry");
        }
        catch (Exception ex) { ModLog.Line("L19-TALK", $"postfiks na ActivationAddon NIE wszedł: {ex.GetType().Name} {ModLog.FirstLine(ex.Message)}"); }
    }

    private static void AddonPost(Location34_Communication __instance, bool __0)
    {
        try { _addonOff = !__0; _addonComm = __instance != null ? __instance.Pointer : IntPtr.Zero; } catch { }
    }

    private static void StopPost() => _addonOff = false;

    internal bool Simulation
    {
        get { var c = Comm; try { return c != null && c.gameObject.activeInHierarchy && c.play; } catch { return false; } }
    }

    private Transform _q2;
    private float _q2At = float.NegativeInfinity;

    internal Transform Quest(string prefix)
    {
        var q = O.Go("Quests");
        if (q == null) return null;
        try
        {
            var t = q.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c != null && c.name.StartsWith(prefix, StringComparison.Ordinal)) return c;
            }
        }
        catch { }
        return null;
    }

    internal Transform Q2
    {
        get
        {
            if (_q2 != null && WorldRefs.Alive(_q2)) return _q2;
            if (Now - _q2At < 1f) return null;
            _q2At = Now;
            _q2 = Quest("Quest 2 ");
            return _q2;
        }
    }

    internal enum Anim { Wash, Table, Sword, Push }

    private readonly Dictionary<Anim, Transform> _anims = new();
    private float _animsAt = float.NegativeInfinity;

    private static readonly (Anim A, string Child)[] AnimMarks =
    {
        (Anim.Wash, "Trigger InToilet"),
        (Anim.Table, "Interactive UnderTable"),
        (Anim.Sword, "TriggerNear"),
        (Anim.Push, "Trigger Look Fingers"),
    };

    internal Transform AnimRoot(Anim a)
    {
        if (_anims.TryGetValue(a, out var t) && t != null && WorldRefs.Alive(t)) return t;
        if (Now - _animsAt < 1f) return null;
        _animsAt = Now;
        var q2 = Q2;
        var sl = q2 != null ? q2.Find("Storyline") : null;
        if (sl == null) return null;
        try
        {
            for (int i = 0; i < sl.childCount; i++)
            {
                var c = sl.GetChild(i);
                foreach (var (an, child) in AnimMarks)
                    if (FindDeep(c, child) != null) _anims[an] = c;
            }
        }
        catch { }
        return _anims.TryGetValue(a, out t) ? t : null;
    }

    internal bool AnimActive(Anim a)
    {
        var t = AnimRoot(a);
        try { return t != null && t.gameObject.activeInHierarchy; } catch { return false; }
    }

    internal static Transform FindDeep(Transform root, string name)
    {
        if (root == null) return null;
        try
        {
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                if (c.name == name) return c;
                var d = FindDeep(c, name);
                if (d != null) return d;
            }
        }
        catch { }
        return null;
    }

    internal Transform GlitchRoot(int n)
    {
        var q2 = Q2;
        try { return q2 != null ? q2.Find("Glitches/GlitchGame " + n) : null; } catch { return null; }
    }

    internal readonly HashSet<int> Lines = new();

    private int _step = 1;

    internal int Step => _step;

    internal void OnLine(int scene, int index, int theme, bool background)
    {
        if (scene != BuildIndex) return;
        if (!Lines.Add(index)) return;
        if (index == NameIntroLine) NameKnown("kwestia [43]");
        if (index == 31 || index == 54 || index == 74 || index == 89 || index == 109 || index == 129 || index == 134 || index == 165)
            ModLog.Line("L19-LINE", $"wiersz [{index}] (krok {_step})");
    }

    private bool _talkWas;

    private void TalkTick()
    {
        bool t = Talking;
        if (t == _talkWas) return;
        _talkWas = t;
        ModLog.Line("L19-TALK", t ? "postać mówi: gra wyłączyła rzeczy na czas rozmowy" : "rozmowa skończona: rzeczy czynne");
    }

    private void StepTick()
    {
        TalkTick();
        int k = _step;
        if (k < 2 && (Lines.Contains(54) || Lines.Contains(56))) k = 2;
        if (k < 3 && Lines.Contains(74)) k = 3;
        if (k < 4 && AnimActive(Anim.Wash)) k = 4;
        if (k < 5 && AnimActive(Anim.Table)) k = 5;
        if (k < 6 && AnimActive(Anim.Sword)) k = 6;
        if (k < 7 && AnimActive(Anim.Push)) k = 7;
        if (k < 8 && FarewellActive) k = 8;
        if (k == _step) return;
        ModLog.Line("L19-STEP", $"krok {_step} -> {k}");
        _step = k;
        Targets.MarkDirty("krok sceny");
    }

    public IReadOnlyList<CharacterDef> Characters => _characters;
    internal CharacterDef GirlDef => _characters[0];

    private MitaPerson Person
    {
        get
        {
            try { var c = Comm; if (c != null && c.mita != null) return c.mita; } catch { }
            try { var l = Life; if (l != null && l.mita != null) return l.mita; } catch { }
            return null;
        }
    }

    internal GameObject Body()
    {
        var mp = Person;
        if (mp == null) return null;
        try
        {
            var a = mp.animMita;
            var go = a != null ? a.gameObject : mp.gameObject;
            return go != null && go.activeInHierarchy ? go : null;
        }
        catch { return null; }
    }

    internal string BodyClip()
    {
        var mp = Person;
        try
        {
            var a = mp?.animMita;
            if (a == null || !a.isActiveAndEnabled) return null;
            var ci = a.GetCurrentAnimatorClipInfo(0);
            if (ci == null || ci.Length == 0) return null;
            return ci[0].clip?.name;
        }
        catch { return null; }
    }

    internal float BodyClipTime()
    {
        try
        {
            var a = Person?.animMita;
            if (a == null || !a.isActiveAndEnabled) return 0f;
            var ci = a.GetCurrentAnimatorClipInfo(0);
            if (ci == null || ci.Length == 0 || ci[0].clip == null) return 0f;
            return a.GetCurrentAnimatorStateInfo(0).normalizedTime * ci[0].clip.length;
        }
        catch { return 0f; }
    }

    private bool _faceDiag, _faceHid;

    private bool FaceHidden
    {
        get
        {
            if (_step <= 5) return AnimActive(Anim.Table) && !Lines.Contains(149) && !SceneBeats.HasFired("l19.peek");
            if (_step == 7) return !Lines.Contains(240) && !SceneBeats.HasFired("l19.push_up") && BodyClip() != "Lies Idle";
            return _step == 8 && _farewellFall;
        }
    }

    private int? Face()
    {
        var mp = Person;
        if (mp == null) return null;
        try
        {
            if (!mp.faceEmotion) return null;
            var a = mp.animMita;
            if (a == null) return null;
            int v = a.GetInteger("FaceEmotion");
            if (!_faceDiag) { _faceDiag = true; ModLog.Line("FACE-READ", $"scena 21: odczyt miny działa ({v})"); }
            if (FaceHidden) { _faceHid = true; return null; }
            if (_faceHid)
            {
                _faceHid = false;
                string w = FaceWatcher.Word(v);
                if (w != null) FaceWatcher.NoteSaid(GirlDef.Key, w);
            }
            return v;
        }
        catch { return null; }
    }

    private Vector3? _prevBody;
    private float _movedAt = float.NegativeInfinity;

    private string Activity()
    {
        var b = Body();
        if (b == null) return null;
        try
        {
            var p = b.transform.position;
            if (_prevBody.HasValue && new Vector2(p.x - _prevBody.Value.x, p.z - _prevBody.Value.z).magnitude > 0.02f) _movedAt = Now;
            _prevBody = p;
        }
        catch { }
        bool moving = Now - _movedAt < 0.4f;
        if (AnimActive(Anim.Table) && _step == 5 && !Lines.Contains(149)) return S("a.under_table");
        if (_step == 6 && !Lines.Contains(195)) return S("a.katana");
        if (_step == 7 && !Lines.Contains(240))
        {
            if (_fallSeen) return S(_upSeen ? "a.stands" : "a.lies");
            if (BodyClip()?.StartsWith("Lies ", StringComparison.Ordinal) ?? false) return S("a.lies");
            int pt = -1;
            try { pt = Loc?.pushType ?? -1; } catch { }
            return pt == 2 ? S("a.push_nohands") : pt == 1 ? S("a.push_fingers") : S("a.push");
        }
        if (_step == 8) return S(_crying ? "a.cries" : _farewellFall ? "a.sits_floor" : "a.stands");
        try { var l = Loc; if (l != null && l.mitaBodyTowel != null && l.mitaBodyTowel.activeInHierarchy) return S("a.towel"); } catch { }
        if (_step <= 1 && !Lines.Contains(4)) return S("a.sits_pc");
        if (moving) return Simulation ? S("a.follows") : S("a.walks");
        return S("a.stands");
    }

    private string GirlDescribe()
    {
        var parts = new List<string>();
        string a = Activity();
        if (!string.IsNullOrEmpty(a)) parts.Add(WalkNav.Capital(a) + ".");
        parts.Add(S(GirlLook()));
        string face = FaceWatcher.NowText(GirlDef);
        if (!string.IsNullOrEmpty(face)) parts.Add(face);
        if (_talkThing != null && _talkThing.Usable && IconShown) parts.Add(S("d.talk_icon"));
        if (ArmedLook() != null) parts.Add(S("d.girl_look"));
        return string.Join(" ", parts);
    }

    private string GirlLook()
    {
        try { var l = Loc; if (l != null && l.mitaBodyTowel != null && l.mitaBodyTowel.activeInHierarchy) return "d.girl_towel"; } catch { }
        return _specsOff ? "d.girl_no_specs" : "d.girl";
    }

    private bool IconShown
    {
        get
        {
            try
            {
                var ic = Changer?.iconQeust;
                return ic != null && ic.gameObject.activeInHierarchy && !ic.hide;
            }
            catch { return false; }
        }
    }

    private bool _named;
    private string _name;

    internal string GirlName
    {
        get
        {
            if (_name != null) return _name;
            string n = null;
            try
            {
                var w = WorldRefs.World;
                string raw = w != null ? GlobalLanguage.GetString("LocationDialogue " + w.nameLocation, NameOnlyLine - 1) : null;
                raw = UiText.Collapse(raw ?? string.Empty).Trim().TrimEnd('?', '!', '.', ' ');
                if (raw.Length > 1 && raw.Length < 20 && !raw.Contains(' ') && !UiText.IsMissingTranslation(raw)) n = raw;
                if (n == null && w != null)
                {
                    string intro = UiText.Collapse(GlobalLanguage.GetString("LocationDialogue " + w.nameLocation, NameIntroLine - 1) ?? string.Empty).Trim();
                    var words = intro.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (words.Length > 0)
                    {
                        string last = words[^1].Trim('.', '!', '?', ',');
                        if (last.Length > 1 && last.Length < 20) n = last;
                    }
                }
            }
            catch { }
            _name = n ?? S("t.girl");
            return _name;
        }
    }

    internal string Label => _named ? GirlName : S("t.girl");

    internal string WS(string key) => _named ? F(key, GirlName, GirlName) : F(key, S("t.someone_cap"), S("t.someone"));

    private void NameKnown(string why)
    {
        if (_named) return;
        _named = true;
        _name = null;
        GirlDef.Name = GirlName;
        ModLog.Line("DLG3D-LABEL", $"postać sceny 21 ma od teraz imię z pliku gry ({why})");
        Targets.MarkDirty("imię postaci");
    }

    public string SpeakerLabel(int theme) => theme == GirlTheme ? Label : null;

    private Target _talkThing;

    public Target CharacterUse(Target t)
    {
        if (t == null || t.Key != CharacterSight.KeyOf(GirlDef)) return null;
        var c = _talkThing;
        return c != null && c.Usable ? c : null;
    }

    private readonly HashSet<IntPtr> _bgFar = new(), _bgClose = new();
    private float _bgAt = float.NegativeInfinity;

    private void FillBackgroundRoots()
    {
        if (_bgFar.Count + _bgClose.Count > 0 && Now - _bgAt < 10f) return;
        _bgAt = Now;
        var l = Life;
        if (l == null) return;
        _bgFar.Clear(); _bgClose.Clear();
        try { var a = l.dialogueFarAway; if (a != null) foreach (var g in a) if (g != null) _bgFar.Add(g.Pointer); } catch { }
        try { var a = l.dialogueClosely; if (a != null) foreach (var g in a) if (g != null) _bgClose.Add(g.Pointer); } catch { }
    }

    public bool BackgroundLine(Dialogue_3DText d)
    {
        if (d == null) return false;
        FillBackgroundRoots();
        try
        {
            var t = d.transform;
            for (int i = 0; i < 8 && t != null; i++)
            {
                IntPtr p = t.gameObject.Pointer;
                if (_bgFar.Contains(p) || _bgClose.Contains(p)) return true;
                t = t.parent;
            }
        }
        catch { }
        int idx = -1;
        try { idx = d.indexString; } catch { }
        return (idx >= 369 && idx <= 398) || (idx >= 401 && idx <= 476);
    }

    private readonly HashSet<IntPtr> _addon = new();
    private float _addonAt = float.NegativeInfinity;

    private void FillAddon()
    {
        if (_addon.Count > 0 && Now - _addonAt < 10f) return;
        _addonAt = Now;
        var c = Comm;
        if (c == null) return;
        _addon.Clear();
        try { var a = c.addonInteractive; if (a != null) foreach (var g in a) if (g != null) _addon.Add(g.Pointer); } catch { }
        try { var a = c.addonObjectsInteractive; if (a != null) foreach (var g in a) if (g != null) _addon.Add(g.Pointer); } catch { }
    }

    private bool AddonThing(GameObject go)
    {
        FillAddon();
        try
        {
            var t = go.transform;
            for (int i = 0; i < 6 && t != null; i++)
            {
                if (_addon.Contains(t.gameObject.Pointer)) return true;
                if (t.name == "Interactives" && i > 0) return true;
                t = t.parent;
            }
        }
        catch { }
        return false;
    }

    public bool KeepFrozen(GameObject go) => go != null && Talking && AddonThing(go);

    private static bool SpeakingNow => Now - Dialogue3DReader.LastAt < 4f || Now - Dialogue3DReader.LastBackgroundAt < 4f;

    private bool BackgroundSpeaking => (Dialogue3DReader.LastBackgroundAt > Dialogue3DReader.LastAt && Now - Dialogue3DReader.LastBackgroundAt < 4f) || AddonOnlyNow;

    private bool AddonOnlyNow
    {
        get
        {
            var c = Comm;
            try { return c != null && _addonOff && _addonComm == c.Pointer && !c.interactiveNow; } catch { return false; }
        }
    }

    private bool ConversationOn
    {
        get
        {
            if (_step >= 6) return false;
            var c = Comm;
            try { return c != null && c.interactiveNow; } catch { return false; }
        }
    }

    private string WaitReason()
    {
        var look = ArmedLook();
        if (look != null) return S(look.Value.Hold ? "s.look_wait_hold" : "s.look_wait");
        if (_step == 6 && !Lines.Contains(173)) return S("s.sword_wait");
        return null;
    }

    public string UseRefusal(Target t)
    {
        if (t == null || !Talking) return null;
        bool addon = false;
        try { addon = (t.Go != null && AddonThing(t.Go)) || (t.Oi != null && AddonThing(t.Oi.gameObject)); } catch { }
        if (t.Kind == TargetKind.Interactive && !addon && t.Key != _talkThing?.Key) return null;
        string wait = WaitReason();
        bool speaking = SpeakingNow || ConversationOn || AddonOnlyNow;
        if (wait != null && !speaking) return F("use.wait_prefix", wait);
        if (speaking) return F(BackgroundSpeaking ? "use.talking_bg" : "use.talking", Label);
        return wait != null ? F("use.wait_prefix", wait) : S("use.not_now");
    }

    public bool QuietModeSentences => _step == 8 && ExitReady;

    public string RoomOf(Vector3 p) => HouseCommon.RoomOfHouse(p);

    public GameWayGoal GameWay(string room)
    {
        if (room != "sypialnia") return null;
        var zone = ExitZoneCollider();
        if (zone == null) return null;
        var feet = WorldRefs.FeetOrZero;
        Vector3 point;
        try
        {
            var t = zone.transform;
            var box = zone.TryCast<BoxCollider>();
            var c = box != null ? t.TransformPoint(box.center) : zone.bounds.center;
            var axis = t.forward; axis.y = 0f;
            if (axis.sqrMagnitude < 1e-4f) axis = Vector3.forward;
            axis.Normalize();
            float half = box != null ? Mathf.Max(0f, box.size.z * t.lossyScale.z * 0.5f - 0.6f) : 0f;
            float along = Mathf.Clamp(Vector3.Dot(feet - c, axis), -half, half);
            point = new Vector3(c.x, feet.y, c.z) + axis * along;
        }
        catch { return null; }
        return new GameWayGoal { Key = "l19:way:out", Point = point, Radius = 0.3f, Zone = zone };
    }

    private Transform _exitZone;

    internal Collider ExitZoneCollider()
    {
        var z = ExitZone();
        try { return z != null && z.gameObject.activeInHierarchy ? z.GetComponent<Collider>() : null; } catch { return null; }
    }

    private Transform ExitZone()
    {
        if (_exitZone != null && WorldRefs.Alive(_exitZone)) return _exitZone;
        _exitZone = null;
        var root = AnimRoot(Anim.Wash);
        if (root == null) return null;
        try
        {
            for (int i = 0; i < root.childCount; i++)
            {
                var c = root.GetChild(i);
                string n = c.name;
                if (n == null || !n.StartsWith("Trigger ", StringComparison.Ordinal)) continue;
                bool latin = true;
                foreach (char ch in n) if (ch > 127) { latin = false; break; }
                if (!latin && c.GetComponent<Collider>() != null) { _exitZone = c; break; }
            }
        }
        catch { }
        return _exitZone;
    }

    public RoomInfo Room(string key) => HouseCommon.Room(key);

    public IReadOnlyList<DoorDef> Doors => _doors;

    public string DoorLabel(DoorDef door, string fromRoom) => null;

    public bool IsEventZone(Collider c)
    {
        try { return c != null && c.GetComponent<Trigger_Event>() != null; } catch { return false; }
    }

    public bool IsBookkeepingZone(Collider c)
    {
        try { return c != null && c.gameObject.name.StartsWith("TriggerRoom ", StringComparison.Ordinal); } catch { return false; }
    }

    public bool SeeThrough(Collider c)
    {
        if (c == null) return false;
        try
        {
            if (c.GetComponent<Renderer>() != null) return false;
            return c.GetComponent<Trigger_MouseEvent>() != null || c.GetComponent<ObjectInteractive>() != null;
        }
        catch { return false; }
    }

    public bool HoldOverride(out string reasonKey, out string sentence)
    {
        reasonKey = null;
        sentence = null;
        bool on = false;
        try { on = Glitch.Active; } catch { }
        if (!on)
        {
            if (FarewellHold(out string s)) { reasonKey = "gate.cutscene"; sentence = s; return true; }
            return false;
        }
        reasonKey = "gate.minigame";
        try { sentence = Glitch.HoldSentence; } catch { }
        return true;
    }

    public string DoorRefusal(DoorDef door, bool locked)
    {
        if (door == null) return null;
        if (door == DoorBedroomToilet && AnimActive(Anim.Wash)) return S("door.locked_bath");
        if (!locked) return null;
        string wait = WaitReason();
        bool speaking = SpeakingNow || ConversationOn || AddonOnlyNow;
        if (wait != null && !speaking) return S("door.locked") + " " + wait;
        if (Talking && speaking) return S("door.locked_talk");
        return wait != null ? S("door.locked") + " " + wait : S("door.locked");
    }

    private static readonly (string Suffix, string Key)[] Things =
    {
        ("Interactive DoorFirst", "oi.front_door"),
        ("Interactive JustDoor", "oi.front_door"),
        ("Interactive FinishDoor", "oi.front_door"),
        ("Interactive ExitLocation", "oi.front_door"),
        ("Glitch/GlitchSphere", "oi.sphere"),
        ("Interactive UnderTable", "oi.under_table"),
        ("Interactive PC", "oi.pc"),
        ("Interactive Book", "oi.books"),
        ("Interactive Photo", "oi.photo"),
        ("Interactive Picture", "oi.picture"),
        ("Interactive StoneFace", "oi.stone"),
        ("Interactive Katana", "oi.katana"),
        ("Interactive Mirror", "oi.mirror"),
        ("Interactive Soap", "oi.soap"),
        ("Interactive Switcher", "oi.switch"),
        ("SwitcherOff", "oi.switch_bath"),
        ("SwitcherOn", "oi.switch_bath"),
        ("Interactive BookDomino", "oi.domino"),
        ("FlashMita", "oi.flash"),
        ("Cartridge Console", "oi.cartridge"),
    };

    public string InteractiveName(string colliderPath, string componentPath)
    {
        foreach (var p in new[] { colliderPath, componentPath })
        {
            if (p == null) continue;
            foreach (var (suf, key) in Things)
                if (p.EndsWith(suf, StringComparison.Ordinal)) return S(key);
            if (p.Contains("/Interactive Click", StringComparison.Ordinal) && p.EndsWith("T", StringComparison.Ordinal)) return S("oi.tpose");
            if (p.EndsWith("/Interactive", StringComparison.Ordinal)) return S("oi.talk");
        }
        return null;
    }

    internal static bool IsCaseInfoThing(Target t)
    {
        if (t?.Go == null) return false;
        try { return t.Go.GetComponentInChildren<ObjectInteractive_CaseInfo>(true) != null; } catch { return false; }
    }

    public string ItemName(string itemObjectName) => itemObjectName;

    public string Plural(string itemName, int n) => null;

    public string HandItemName(string objectName) => null;

    public void AddTargets(List<Target> list)
    {
        _talkThing = null;
        GameObject talkGo = null;
        try { talkGo = Changer?.objectInteractive; } catch { }
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var t = list[i];
            if (t.Kind != TargetKind.Interactive) continue;
            bool talk = (talkGo != null && t.Go != null && t.Go.Pointer == talkGo.Pointer) || (t.Path != null && t.Path.EndsWith("/Interactive", StringComparison.Ordinal) && t.Name == S("oi.talk"));
            if (talk) { _talkThing = t; list.RemoveAt(i); continue; }
            if (t.Path != null && t.Path.EndsWith("Glitch/GlitchSphere", StringComparison.Ordinal)) t.Glows = true;
        }

        AddGirl(list);
        AddSpheres(list);
        AddCarrot(list);
        AddFigure(list);
    }

    private void AddGirl(List<Target> list)
    {
        var body = Body();
        if (body == null || GirlHidden) return;
        Collider col = null;
        try { col = body.GetComponent<Collider>(); if (col != null && (!col.enabled || col.isTrigger)) col = null; } catch { }
        Vector3 feet = Vector3.zero;
        try { feet = body.transform.position; } catch { }
        list.Add(new Target
        {
            Key = CharacterSight.KeyOf(GirlDef),
            Group = TargetGroup.Characters,
            Kind = TargetKind.Character,
            Name = GirlDef.Name,
            Go = body,
            Col = col,
            Pos = () => { try { return body.transform.position + Vector3.up * 0.9f; } catch { return feet; } },
            Room = RoomOf(feet),
            Describe = GirlDescribe,
            Path = "postac21",
            OnRemote = ArmedLook() != null ? GirlRemote : null,
        });
    }

    private void AddSpheres(List<Target> list)
    {
        for (int n = 1; n <= 4; n++)
        {
            var root = GlitchRoot(n);
            if (root == null) continue;
            Transform sphere = null;
            try { if (!root.gameObject.activeInHierarchy) continue; sphere = root.Find("Glitch/GlitchSphere"); } catch { continue; }
            if (sphere == null) continue;
            try { if (!sphere.gameObject.activeInHierarchy) continue; } catch { continue; }
            bool usable = list.Any(t => t.Kind == TargetKind.Interactive && t.Go != null && t.Usable && t.Path != null && t.Path.Contains("GlitchGame " + n + "/", StringComparison.Ordinal));
            bool frozen = list.Any(t => t.Kind == TargetKind.Interactive && t.Go != null && t.Path != null && t.Path.Contains("GlitchGame " + n + "/", StringComparison.Ordinal));
            if (usable || frozen) continue;
            int num = n;
            var st = sphere;
            Vector3 at;
            try { at = st.position; } catch { continue; }
            list.Add(new Target
            {
                Key = "l19:sphere:" + n,
                Group = TargetGroup.Things,
                Kind = TargetKind.State,
                Name = S("t.sphere_seen"),
                Go = st.gameObject,
                Pos = () => { try { return st.position; } catch { return at; } },
                Room = RoomOf(at),
                Glows = true,
                Describe = () => S("d.sphere") + LagLine(num) + (LookGlitchArmed(num) ? " " + S("d.sphere_look") : string.Empty),
                Path = "(kula błędu " + n + ")",
                OnRemote = () => SphereLook(num),
                OnUse = shift => SphereLook(num),
            });
        }
    }

    public bool ThingVisible(Target t) => true;

    private string LagLine(int n) => n >= 1 && n <= 4 && GlitchPending(n) ? " " + S("d.lag" + n) : string.Empty;

    private static int SphereNumber(string path)
    {
        if (path == null) return 0;
        int i = path.IndexOf("GlitchGame ", StringComparison.Ordinal);
        if (i < 0 || i + 11 >= path.Length) return 0;
        char c = path[i + 11];
        return c >= '1' && c <= '4' ? c - '0' : 0;
    }

    public string DescribeExtra(Target t)
    {
        if (t == null) return null;
        if (t.Kind == TargetKind.Interactive && t.Path != null)
        {
            if (t.Path.EndsWith("Interactive DoorFirst", StringComparison.Ordinal)) return S("d.front_first");
            if (t.Path.EndsWith("Interactive JustDoor", StringComparison.Ordinal)) return S("d.front_again");
            if (t.Path.EndsWith("Interactive FinishDoor", StringComparison.Ordinal)) return S("d.front_finish");
            if (t.Path.EndsWith("Interactive ExitLocation", StringComparison.Ordinal)) return S("d.front_exit");
            if (t.Path.EndsWith("Glitch/GlitchSphere", StringComparison.Ordinal)) return S("d.sphere") + LagLine(SphereNumber(t.Path)) + " " + S("d.sphere_use");
            if (t.Path.EndsWith("Interactive BookDomino", StringComparison.Ordinal)) return S("d.domino");
            if (t.Name == S("oi.tpose")) return S("d.tpose");
            if (IsCaseInfoThing(t)) return S("d.talk_about");
        }
        return null;
    }

    internal bool LookGlitchArmed(int n)
    {
        var root = GlitchRoot(n);
        if (root == null) return false;
        try
        {
            var t = root.Find("Glitch/Look Glitch");
            if (t == null || !t.gameObject.activeInHierarchy) return false;
            var me = t.GetComponent<Trigger_MouseEvent>();
            return me != null && me.enabled;
        }
        catch { return false; }
    }

    internal bool LookGlitchPending(int n)
    {
        var root = GlitchRoot(n);
        try { return root != null && root.Find("Glitch/Look Glitch") != null; } catch { return false; }
    }

    private int _gazeWait;
    private float _gazeAt;
    private int _gazeSphere;

    private Vector3? SpherePoint(int n)
    {
        var root = GlitchRoot(n);
        try { var s = root?.Find("Glitch/GlitchSphere"); return s != null ? s.position : (Vector3?)null; } catch { return null; }
    }

    private void SphereLook(int n)
    {
        var p = SpherePoint(n);
        if (!p.HasValue) { Say(Localization.Strings.T("walk.not_now")); return; }
        if (!LookGlitchPending(n))
        {
            Look.CancelAround("kula");
            Look.AimAt(p.Value);
            Say(S("gaze.done"));
            return;
        }
        if (Talking)
        {
            _gazeWait = n;
            ModLog.Line("L19-GAZE-WAIT", $"kula {n}: postać mówi; spojrzenie po końcu rozmowy");
            Say(F("gaze.talking", Label));
            return;
        }
        if (Gameplay.GameplayGate.Mode != Gameplay.GameplayMode.Walk) { Say(Localization.Strings.T("walk.not_now")); return; }
        Look.CancelAround("kula");
        Look.AimAt(p.Value);
        var feet = WorldRefs.FeetOrZero;
        float d = new Vector2(p.Value.x - feet.x, p.Value.z - feet.z).magnitude;
        _gazeSphere = n;
        _gazeAt = Now;
        ModLog.Line("L19-GAZE", FormattableString.Invariant($"kula {n}: wzrok na kulę (G), {d:F2} m, bryła gry {(LookGlitchArmed(n) ? "czynna" : "nieczynna")}"));
        Say(F("gaze.look", Geo.Meters(d)));
    }

    private void GazeTick()
    {
        if (_gazeWait > 0 && !Talking && Gameplay.GameplayGate.Mode == Gameplay.GameplayMode.Walk)
        {
            int n = _gazeWait;
            _gazeWait = 0;
            ModLog.Line("L19-GAZE-WAIT", $"kula {n}: rozmowa skończona; spojrzenie teraz");
            SphereLook(n);
        }
        if (_gazeSphere > 0 && Now - _gazeAt > 1.2f)
        {
            int n = _gazeSphere;
            _gazeSphere = 0;
            if (LookGlitchPending(n) && LookGlitchArmed(n))
            {
                ModLog.Line("L19-GAZE", $"kula {n}: gra nie zareagowała w 1,2 s");
                Say(S("gaze.far"));
            }
            else ModLog.Line("L19-GAZE", $"kula {n}: gra zareagowała na spojrzenie");
        }
    }

    private static void Say(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        A11y.Speech.SayVerbatim(text, "walk-nav");
    }

    private const string Monitor = HouseCommon.Bedroom + "/PC Monitor/CanvasMonitor";

    public void CollectWorldTexts(List<WorldText> list)
    {
        if (!O.Active(Monitor)) return;
        if (_step == 1 && !SceneBeats.HasFired("l19.back_to_pc")) return;
        string text = null;
        try
        {
            if (O.Active(Monitor + "/Game"))
            {
                string name = TextAt(Monitor + "/Game/Background/Frame/TextName");
                string line = TextAt(Monitor + "/Game/Background/Frame/Text");
                if (!string.IsNullOrEmpty(line)) text = F("text.monitor_game", string.IsNullOrEmpty(name) ? line : name + ": " + line);
            }
            else if (O.Active(Monitor + "/Desktop"))
            {
                var icons = new List<string>();
                for (int i = 1; i <= 4; i++)
                {
                    string s = TextAt(Monitor + "/Desktop/File " + i + "/Text");
                    if (!string.IsNullOrEmpty(s)) icons.Add(s);
                }
                if (icons.Count > 0) text = F("text.monitor_desktop", string.Join(", ", icons));
            }
        }
        catch { }
        if (string.IsNullOrEmpty(text)) return;
        list.Add(new WorldText
        {
            Key = "monitor",
            Prefix = S("text.monitor"),
            Text = text,
            Position = O.PosOf(HouseCommon.Bedroom + "/PC Monitor", new Vector3(-5.41f, 1.37f, -3.67f)),
            Go = O.Go(HouseCommon.Bedroom + "/PC Monitor"),
            StableSeconds = 0.8f,
            ReadDistance = 6f,
            ReadDuringAnimation = true,
        });
    }

    private string TextAt(string rel)
    {
        if (!O.Active(rel)) return null;
        try
        {
            var tx = O.Go(rel)?.GetComponent<Text>();
            if (tx == null) return null;
            string s = UiText.Collapse(Location2.Location2Profile.TextOf(tx) ?? string.Empty);
            return s.Length == 0 || UiText.IsMissingTranslation(s) ? null : s;
        }
        catch { return null; }
    }

    public IReadOnlyList<IPuzzle> Puzzles => Array.Empty<IPuzzle>();

    public IReadOnlyList<Gameplay.IMinigame> Minigames => _minigames;

    public void TickBeats()
    {
        Glitch.Watch();
        StepTick();
        GazeTick();
        FindsTick();
        BeatsTick();
        FinaleTick();
    }

    public int CoverageCut() => 0;

    public IReadOnlyList<FurnitureDef> Furniture => Location19Furniture.All;

    public IReadOnlyList<(string Path, string Room)> FurnitureRoots => HouseCommon.RoomRoots;

    public GameObject FindObject(string path)
    {
        if (path == Location19Furniture.BookTable) return BookTable();
        return O.Go(path);
    }

    private GameObject BookTable()
    {
        var k = O.Go(HouseCommon.Kitchen);
        if (k == null) return null;
        try
        {
            var t = k.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                var c = t.GetChild(i);
                if (c != null && c.name.EndsWith(" Book Table", StringComparison.Ordinal)) return c.gameObject;
            }
        }
        catch { }
        return null;
    }
}
#endif

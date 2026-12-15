#if FULL
using MiSideAccess.A11y.RealTime;

namespace MiSideAccess.Scenes.Location6;

internal static partial class Location6Track
{
    internal const float ActiveFrom = 0.517f;
    internal const float Step = 0.05f;
    internal const float Switch1 = 15.0f, Switch2 = 41.83f;
    internal const float StandFrom = 33.28f;
    internal const float KillAt = 68.03f;

    private static short[] _v, _fast;
    private static List<int>[] _fastAt;

    private static void Load()
    {
        if (_v != null) return;
        _v = Decode(Data);
        _fast = Decode(Fast);
        _fastAt = new List<int>[SampleCount];
        for (int i = 0; i + 7 < _fast.Length; i += 8) (_fastAt[_fast[i]] ??= new List<int>()).Add(i);
    }

    private static short[] Decode(string b64)
    {
        var bytes = Convert.FromBase64String(b64);
        var r = new short[bytes.Length / 2];
        Buffer.BlockCopy(bytes, 0, r, 0, r.Length * 2);
        return r;
    }

    private static GuideBox Box(short[] a, int o) => GuideBox.Make(a[o] / 100f, a[o + 1] / 100f, a[o + 2] / 10f, a[o + 3] / 100f, a[o + 4] / 100f);

    internal static GuideBox Zone(int sample, int zone)
    {
        Load();
        sample = Math.Clamp(sample, 0, SampleCount - 1);
        return Box(_v, (sample * 3 + zone) * 5);
    }

    internal static GuideBox ZoneAt(float t, int zone)
    {
        Load();
        float f = t / Step;
        int a = Math.Clamp((int)Math.Floor(f), 0, SampleCount - 1);
        int b = Math.Min(a + 1, SampleCount - 1);
        float w = Math.Clamp(f - a, 0f, 1f);
        var list = _fastAt[a];
        if (list != null)
        {
            int sub = (int)Math.Round(w * 5f);
            if (sub <= 0) return Zone(a, zone);
            if (sub >= 5) return Zone(b, zone);
            foreach (int o in list) if (_fast[o + 1] == zone && _fast[o + 2] == sub) return Box(_fast, o + 3);
        }
        int oa = (a * 3 + zone) * 5, ob = (b * 3 + zone) * 5;
        float L(int i) => _v[oa + i] * (1f - w) + _v[ob + i] * w;
        float ya = _v[oa + 2] / 10f, yb = _v[ob + 2] / 10f;
        float dy = ((yb - ya + 540f) % 360f) - 180f;
        return GuideBox.Make(L(0) / 100f, L(1) / 100f, ya + dy * w, L(3) / 100f, L(4) / 100f);
    }

    internal sealed class Forecast : IGuideForecast
    {
        public Forecast() { Load(); }

        public float Step => Location6Track.Step;
        public int Samples => SampleCount;

        public int ZonesAt(int s, GuideBox[] buf)
        {
            Load();
            if ((s + 1) * Step < ActiveFrom) return 0;
            int n = 0;
            for (int d = -1; d <= 1; d++)
            {
                int ss = s + d;
                if (ss < 0 || ss >= SampleCount || ss * Step < ActiveFrom - Step) continue;
                for (int z = 0; z < 3; z++) if (n < buf.Length) buf[n++] = Zone(ss, z);
            }
            for (int d = -1; d <= 0; d++)
            {
                int ss = s + d;
                if (ss < 0 || ss >= SampleCount || _fastAt[ss] == null) continue;
                foreach (int o in _fastAt[ss]) if (n < buf.Length) buf[n++] = Box(_fast, o + 3);
            }
            return n;
        }
    }
}
#endif

namespace NubArca.Api.Lithophanes;

// Which algorithm drew a lithophane's checkpoints (pixel map, strips) and its
// STL. Checkpoints are only ever combined with checkpoints of the same engine:
// a job that resumes across an upgrade rebuilds what the new engine would draw
// differently instead of assembling strips of two engines into one STL.
//
// RAISE Current WITH EVERY CHANGE to what LithophaneImage, LithophaneMesh,
// LithophaneSurface, LithophaneProjection, LithophaneText, LithophaneCap or the
// geometry in LithophaneSettings/LithophaneGrid produce for an existing
// settings JSON. LithophaneEngineTests pins a fingerprint of that output and
// fails until the number is raised. A change to the pixel map also raises
// MapCompatibleSince to the new Current.
public static class LithophaneEngine
{
    // Every project created before engines were numbered (0.4.9–0.4.25). The
    // geometry changed several times under this one number (soft finish noise
    // in 0.4.20, the plug tube joint in 0.4.21, the inner ring and the
    // photo-centred projection in 0.4.23), so which of those algorithms drew a
    // given legacy checkpoint cannot be proven. Legacy checkpoints are never
    // reused; legacy STLs are kept exactly as they are.
    public const int Legacy = 1;

    // 0.4.26: the first engine with a proven identity.
    public const int Current = 2;

    // The oldest engine whose pixel map is byte-for-byte the map Current draws.
    public const int MapCompatibleSince = 2;

    public static bool MapReusable(int mapEngine) => mapEngine >= MapCompatibleSince && mapEngine <= Current;

    // Written into the 80-byte STL header, so the file names its own engine.
    public static string StlHeader => $"NubArca spherical lithophane engine {Current}; millimetres";
}

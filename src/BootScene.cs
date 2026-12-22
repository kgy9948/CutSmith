// EditNow 부팅 애니메이션 장면 (NowKit/Boot/gen_boot.py 가 만든 파일. 고치려면 거기서)
internal static class BootScene
{
    public static readonly int Light = 0xFF9A56, Dark = 0xC92C86, Ms = 980;
    public static readonly string[] Parts =
    {
        "S|M44,41H36.5a5,5 0 0,0 -5,5v17a5,5 0 0,0 5,5H44|x 60 400 -34 0",
        "S|M64,41H71.5a5,5 0 0,1 5,5v17a5,5 0 0,1 -5,5H64|x 60 400 34 0",
        "S|M54,46V76|a 330 420 0 1;x 330 620 -24 18 io;x 640 860 0 -18 b",
        "F|M46.5,30h15a2,2 0 0,1 2,2v5.5l-9.5,9.5l-9.5,-9.5V32a2,2 0 0,1 2,-2z|a 330 420 0 1;x 330 620 -24 18 io;x 640 860 0 -18 b",
        "W|800",
    };
}

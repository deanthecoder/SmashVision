// Code authored by Dean Edis (DeanTheCoder).
// Anyone is free to copy, modify, use, compile, or distribute this software,
// either in source code form or as a compiled binary, for any purpose.
//
// If you modify the code, please retain this copyright header,
// and consider contributing back to the repository or letting us know
// about your modifications. Your contributions are valued!
//
// THE SOFTWARE IS PROVIDED AS IS, WITHOUT WARRANTY OF ANY KIND.

namespace SmashTV;

internal sealed partial class Screen
{
    private static readonly Sprite s_attackDrone = Steel(
        " #               # ",
        " #s#    ###    #s# ",
        " #ms# ##sss## #sm# ",
        " #Ssm#ssmmmms#msS# ",
        "#saam#mSSSSSm#maas#",
        "#mcSSb#######bSScm#",
        "#mSSb#rRr#rRr#bSSm#",
        " #bbS#brR#Rrb#Sbb# ",
        " #mm##mSbbbSm##mm# ",
        " #SS# #mSSSm# #SS# ",
        "  ##   #bSb#   ##  ",
        "        ###        ",
        "                   ");

    private static readonly Sprite s_helperDrone = Steel(
        "     ###     ",
        "   ##WLs##   ",
        " ##sGGGGGs## ",
        "#s#Gg###gG#s#",
        "#LmG#GLG#GmL#",
        "#G#g#GGG#g#G#",
        "#g##g###g##g#",
        " #  #sSm#  # ",
        "     ###     ");

    private static readonly Sprite s_armourPip = Steel(
        "  WWW  ",
        "WWsssWW",
        "WsssssW",
        " WsssW ",
        "  WsW  ",
        "   W   ");

    private static readonly Sprite s_chipPip = Steel(
        " a a a ",
        " WWWaa ",
        "aW###aa",
        " a#W#a ",
        "aa###aa",
        " aaaaa ",
        " a a a ");

    private static readonly (int Height, Sprite Mask)[] s_swarmShadow =
        [(12, s_attackDrone with { AnchorX = 9, AnchorY = 6 })];
    private static readonly (int Height, Sprite Mask)[] s_helperShadow =
        [(10, s_helperDrone with { AnchorX = 6, AnchorY = 4 })];

    private static readonly Sprite s_mine = Steel(
        "      ###      ",
        "  ## #WWs# ##  ",
        " #Ws#ssssS#sS# ",
        " #sWaaaaaaasS# ",
        "  #aa##S##aa#  ",
        " ##a#SSSSS#a## ",
        "#Ws#SSrrrSS#ss#",
        "#ss#SS###SS#sS#",
        "#SS#SSSSSSS#SS#",
        " ##a#SSSSS#a## ",
        "  #sa#####as#  ",
        " #sSsaaaaasSS# ",
        " #SS#SSSSS#SS# ",
        "  ## #SSS# ##  ",
        "      ###      ");

    private static readonly Sprite s_mount = Steel(
        "###########################",
        "#WWsssssssssssssssssssssWW#",
        "#sSS##S#############S##SSs#",
        "#sW##a#SSSSSSSSSSSSS#a##Ws#",
        "#s##aa#S###########S#aa##s#",
        "#s#aa#S#############S#aa#s#",
        "#s#a#S###############S#a#s#",
        "#s##S#################S##s#",
        "#s#S###################S#s#",
        "#s#S###################S#s#",
        "#S#S###################S#S#",
        "#S#S###################S#S#",
        " #S#S#################S#S# ",
        "  #S#S###############S#S#  ",
        "   #S#SS###########SS#S#   ",
        "    #SSSsssssssssssSSS#    ",
        "     #################     ");

    private static Sprite Steel(params string[] rows)
    {
        var pixels = string.Concat(rows).Select(c => c switch
        {
            '#' => 0xff090d16, 'S' => 0xff394452, 's' => 0xff8997a3, 'W' => 0xffe7faff,
            'a' => 0xffeaa533, 'r' => 0xff831310, 'R' => 0xffff2416,
            'm' => 0xff586879, 'b' => 0xff212b39, 'c' => 0xffb45d32,
            'g' => 0xff105d49, 'G' => 0xff27bd78, 'L' => 0xff9effbb, _ => 0u
        }).Select(c => (int)c).ToArray();
        return new(rows[0].Length, rows.Length, 0, 0, pixels);
    }
}

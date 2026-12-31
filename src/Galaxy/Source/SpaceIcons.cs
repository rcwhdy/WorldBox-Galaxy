using System.Collections.Generic;
using UnityEngine;

namespace Galaxy
{
    /// <summary>
    /// Small runtime-drawn pixel-art icons for the Galaxy HUD. The sprites use
    /// point filtering so they stay crisp like the game's own pixel art.
    /// </summary>
    public static class SpaceIcons
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        internal static readonly Dictionary<char, Color32> Palette = BuildPalette();

        private static readonly string[] ModernHouseArt =
        {
            ".....................R........",
            ".....................k........",
            "......kkkkkkkk......kkk.......",
            "......kwsssggk.......k........",
            "......kSdddggk.......k........",
            "......kSdddggk.......k........",
            "...kkkkkkkkkkkkkkkkkkkkkkk....",
            "...kwSSSSSSSSSSSSSSSSSSSgk....",
            "...kdddddddddddddddddddddk....",
            "...kSSSSSSSSSSSSSSSSSSggdk....",
            "...kSnBSnBSnBSnBSnBSSSggdk....",
            "...kSbcSbcSbcSbcSbcSSSggdk....",
            ".kkkkkkkkkkkkkkSSSSSSSggdk....",
            ".kwSSSSSSSSSSgkSSSSSSSggdk....",
            ".kddddddddddddkBSnBSSSggdk....",
            ".kaaaaaaaaaggdkcSbcSSSggdk....",
            ".kanBakkkkkggdkSSSSSSSggdk....",
            ".kabcakbbdkggdkSSSSSSSggdk....",
            ".kaaaakbbdkggdkBSnBSSSggdk....",
            ".kaaaaknndkggdkcScySSSggdk....",
            ".kggggknndkddnkgggggggddnk....",
            ".kkkkkkkkkkkkkkkkkkkkkkkkkkk.."
        };

        private static readonly string[] HighriseArt =
        {
            "...................R........",
            "...................k........",
            "........kkkkkkkk..kkk.......",
            "........kwsssggk...k........",
            "........kSdddggk...k........",
            "........kSdddggk...k........",
            ".....kkkkkkkkkkkkkkkkkkk....",
            ".....kwSSSSSSSSSSSSSSSgk....",
            ".....kdddddddddddddddddk....",
            ".....kssssssssssssssggdk....",
            ".....ksnBsnBsnBsnBssggdk....",
            ".....ksbcsbcsbcsbcssggdk....",
            ".....kssssssssssssssggdk....",
            ".....kssssssssssssssggdk....",
            ".....ksnBsnBsnBsnBssggdk....",
            ".....ksbcsbcsbcsbcssggdk....",
            ".....kssssssssssssssggdk....",
            ".....kssssssssssssssggdk....",
            ".....ksnBsnBsnBsnBssggdk....",
            ".....ksbcscysbcsbcssggdk....",
            ".....kssssssssssssssggdk....",
            ".....kssssssssssssssggdk....",
            ".....ksnBsnBsnBsnBssggdk....",
            ".....ksbcsbcsbcsbcssggdk....",
            ".....kssssssssssssssggdk....",
            ".....kssssssssssssssggdk....",
            ".kkkkkkkkkkkkkksnBssggdk....",
            ".kwSSSSSSSSSSgksbcssggdk....",
            ".kddddddddddddksssssggdk....",
            ".kaaaaaaaaaggdksssssggdk....",
            ".kanBakkkkkggdksnBssggdk....",
            ".kabcakbbdkggdkscyssggdk....",
            ".kaaaakbbdkggdksssssggdk....",
            ".kaaaaknndkggdksssssggdk....",
            ".kggggknndkddnkgggggddnk....",
            ".kkkkkkkkkkkkkkkkkkkkkkkkk.."
        };

        private static readonly string[] FusionTowerArt =
        {
            "..............R...............",
            "..............k...............",
            ".............kkk..............",
            ".............ksk..............",
            ".........kkkkkkkkkkk..........",
            ".........kwssssssggk..........",
            ".........knnnnnnnndk..........",
            ".........kwssssssggk..........",
            ".........kwssssssggk..........",
            ".........kwssssssggk..........",
            ".........kwssssssggk..........",
            ".........kwssssssggk..........",
            ".........kwssssssggk..........",
            ".........kwooooooaak..........",
            "........kwwsssssSgggk.........",
            "........kwwsssssSgggk.........",
            "........kwwsssssSgggk.........",
            "........kwwsssssSgggk.........",
            "........kwwsssssSgggk.........",
            "........kwwsssssSgggk.........",
            ".......kwssssssssSgggk........",
            ".......kwssssssssSgggk........",
            ".......kdddddddddddddk........",
            ".....kkkkkkkkkkkkkkkkkkk......",
            ".....kwSSSSSSSSSSSSSSSgk......",
            ".....kdddddddddddddddddk......",
            ".....ksnBsnBsnBsnBsgggdk......",
            ".....ksbcsbcsbcsbcsgggdk......",
            ".....kssssssssssssssskSgkk....",
            ".....kssssssssssssssskSgkk....",
            ".kkkkkkkkkkkkkksnBsnBkSkkkkk..",
            ".kwSSSSSSSSSSgkscysbckkwsssgk.",
            ".kddddddddddddksssssskkwSSSgk.",
            ".kaaakaoooooooooooooaakwoaagk.",
            ".kanBakkkkkggdksnBsnBkkwsssgk.",
            ".kabcakbbdkggdksbcsbckkwsssgk.",
            ".kaaaakbbdkggdksssssskkwsssgk.",
            ".kaaaaknndkggdksssssskkSSSggk.",
            ".kggggknndkddnkgggggggkdddddk.",
            ".kkkkkkkkkkkkkkkkkkkkkkkkkkkk."
        };

        private static readonly string[] ObservatoryArt =
        {
            "......................kkk.......",
            ".....................kwwk.......",
            "....................kwgk........",
            "...................kwgk.........",
            "..................kwgk..........",
            ".............kknkkwgk...........",
            "...........kkwknkwgkk...........",
            "..........kwwskkwgkggk..........",
            ".........kwwsskkksSggdk.........",
            ".........kwsssknksSggdk.........",
            "........kwssssknkSSgggdk........",
            "........kwssssknkSSgggdk........",
            "........kSSSSSknkgggggdk........",
            ".....kkkkddddddddddddddkkkkk....",
            ".....kwSSSSSSSSSSSSSSSSSSSgk....",
            ".....kdddddddddddddddddddddk....",
            ".....kssssssssssssssssssggdk....",
            ".....ksnBsnBsnBsnBsnBsssggdk....",
            ".kkkkkkkkkkkkbcsbcsbcsssggdk....",
            ".kwSSSSSSSSgksssssssssssggdk....",
            ".kddddddddddksssssssssssggdk....",
            ".kaaaaaaaggdknBsnBsnBsssggdk....",
            ".kanBanBaggdkbcsbcsbcsssggdk....",
            ".kabcabcaggdksssssssssssggdk....",
            ".kgggggggddnkgggggggggggddnk....",
            ".kkkkkkkkkkkkkkkkkkkkkkkkkkkkk.."
        };

        private static readonly string[] ResearchInstituteArt =
        {
            "....................................",
            ".....kkkk...........................",
            ".....kRok...........................",
            ".....kwsk...........................",
            ".....kwsk..kkkk.....................",
            ".....kRak..kRok.....................",
            ".....kRak..kwsk...kkkkkkkkkk........",
            ".....ksgk..kwsk...kwsgkkwsgk........",
            ".....ksgk..kRak...kddgkkddgk........",
            ".....ksgk..kRakkkkkkkkkkkkkkkkkkkk..",
            ".....ksgk..ksgkwSSSSSSSSSSSSSSSSgk..",
            ".....ksgk..ksgkddddddddddddddddddk..",
            ".....ksgk..ksgksssssssssssssssggdk..",
            ".....ksgk..ksgksnBsnBsnBsnBsssggdk..",
            ".....ksgk..ksgksbcsbcsbcsbcsssggdk..",
            ".kkkkkkkkkkkkkkkkkkkkkksssssssggdk..",
            ".kwSSSSSSSSSSSSSSSSSSgksssssssggdk..",
            ".kddddddddddddddddddddkBsnBsssggdk..",
            ".kaaaaaaaaaaaaaaaaaggdkcsbcsssggdk..",
            ".kanBakkkkkkkkanBaaggdksssssssggdk..",
            ".kabcakSSSSSgkabcaaggdksssssssggdk..",
            ".kaaaakgggggdkaaaaaggdkBsnBsssggdk..",
            ".kaaaakSSSSSgkaaaaaggdkcsbcsssggdk..",
            ".kanBakgggggdkanBaaggdksssssssggdk..",
            ".kggggkSSSSSgkgggggddnkgggggggddnk..",
            ".kkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkk.."
        };

        private static readonly string[] FusionLabArt =
        {
            "....................................",
            "....................................",
            "...kkkkkkkkk........................",
            "..ksssssssggk.......................",
            "..knnnnnnnndk.......................",
            "..kwssssssggkkkkkkkkkk..............",
            "...kwssssggkksssssssggk.............",
            "...kwssssggkknnnnnnnndk.............",
            "....kwssggk.kwssssssggk.............",
            "....kwssggk..kwssssggk..kkkkkk......",
            "....kwssggk..kwssssggkkkwwsssgkk....",
            "....kwssggk...kwssggkkwwsssssgggk...",
            "...kwwsssggk..kwssggkwwssssssSggdk..",
            "...kwssssggk..kwssggkwsssssssSggdk..",
            "..kwsssssSggk.kwssgkwsssssssSSgggdk.",
            "..kwsssssSggkkwwssskwsssssssSSgggdk.",
            "..kdddddddddkkwsssskSSSSSSSSgggggdk.",
            ".kkkkkkkkkkkkkkkssskddddddddddddddk.",
            ".kwSSSSSSSSSSSgksskkkkkkkkkkkkkkkkk.",
            ".kdddddddddddddkddkwSSSSSSSSSSSSSgk.",
            ".kaaaaaaaaakkkkkkkkkkdddddddddddddk.",
            ".kanBanBanBkSSSSSSSSkssssssssssggdk.",
            ".kabcabcabckddddddddkBsnBsnBsssggdk.",
            ".kaaaaaaaaaaggdk..ksbcsbcsbcsssggdk.",
            ".kggggggggggddnk..kggggggggggggddnk.",
            ".kkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkkk."
        };

        private static readonly string[] BaseConstructionArt =
        {
            "......R.........................",
            "......k.........................",
            "....kkkkkkk.....................",
            "....ka.kooooooooooooooooooooak..",
            "....k.aaa.k...........k.........",
            "....koaaaaaaook.......k.........",
            "....koaaaok...........k.........",
            "....ka...ak...........k.........",
            "....k.aaa.k...........k.........",
            "....k..a..k...........k.........",
            "....koaaaok...........k.........",
            "....ka...ak...........kk........",
            "....k.aaa.k.....................",
            "....koaaaaaaook.................",
            "....koaaaok............kkkkk....",
            "....ka...ak...........kwsssgk...",
            "....k.aaa.k...........kwSSSgk...",
            "....k..a..k...........kwoaagk...",
            "....koaaaok...........kwsssgk...",
            "....ka...ak...........kwsssgk...",
            ".kkkkkkkkkkkkkkkkkkkkkkkkkkkkkk.",
            ".kwSSSSSSSSkkkkkkkkkkSSSSSSSSgk.",
            ".kdddddddddkddddddddkdddddddddk.",
            ".ksssssssssknnnnnnnnkssssssggdk.",
            ".kgggggggggknnnnnnnnkggggggddnk.",
            ".kkkkkkkkkkkkkkkkkkkkkkkkkkkkkk."
        };

        private static readonly string[] BaseRuinArt =
        {
            "................................",
            "................................",
            "................................",
            "................................",
            "................................",
            "................................",
            "................................",
            "................................",
            "................................",
            "................................",
            "................................",
            "......kkkkkk....................",
            ".....kgssssdk...................",
            ".....kogggkdk...................",
            ".....kokggkdk...................",
            ".....kogkoggk...................",
            "....kkossssdgkk.k...k...k...k...",
            "...kdkoodgkddggkdk.kdk.kdk.kdk..",
            "...kdgokdgkddgkgdgkkdgkkdgkkdk..",
            "...kdgsgnddoRnyodggkdgskdgskdk..",
            "...kdgsndgsndgsndgsndgsndgsndk..",
            "..kkdgsndgsndgsdwwwwwwwwwwwddk..",
            ".kdwwwwwwwwwwwwsssssssssggggwdk.",
            ".ksoydsssssssssdnnnnnnnnnnndggk.",
            ".kdnnnnnnnnnnnnnnnnnnnnnnnnnndk.",
            "..kkkkkkkkkkkkkkkkkkkkkkkkkkkk.."
        };

        private static readonly string[] SatelliteArt =
        {
            "................k...............",
            "...............kwk..............",
            "..............ksssk.............",
            ".............ksssssk............",
            "............kgggggggk...........",
            "..........kkgggggggggkk.........",
            ".........kWWWWWWsWWWWWWk........",
            ".kkkkkkkkknnnnnnsnnnnnnkkkkkkkk.",
            "ksssssssssskkdsssgdkkssssssssssk",
            "kgBBBbBBBbgkkswWsgdkkgBBBbBBBbgk",
            "kgBBBbBBBbgkkswWygdkkgBBBbBBBbgk",
            "kgBBBbBBBbgkkswWsgdkkgBBBbBBBbgk",
            "kgbbbbbbbbgkkswWsgdkkgbbbbbbbbgk",
            "kgBBBbBBnbgwwoyyoodwwgBBBbBBnbgk",
            "kgBBBbBnnbgssswWsgdssgBBBbBnnbgk",
            "kgBBBbnnnbgnnswWsgdnngBBBbnnnbgk",
            "kgbbbbbbbbgkkswWsgdkkgbbbbbbbbgk",
            "kgBBnbnnnbgkkswWsgdkkgBBnbnnnbgk",
            "kgBnnbnnnbgkkgwwwsgkkgBnnbnnnbgk",
            "kggggggggggkkdsssgdkkggggggggggk",
            ".kkkkkkkkkk.kdcbcbgk.kkkkkkkkkk.",
            ".............kkkkkk.............",
            "................................",
            "................................",
            "................................",
            "................................",
            "................................",
            "................................"
        };

        private static readonly string[] StationArt =
        {
            "................k.................",
            "...............kRk................",
            "..kkkkk..kkkkk.kwk..kkkkk..kkkkk..",
            ".kssssskkssssskkdk.kssssskksssssk.",
            ".kgBBBgkkgBBBgkkdkkkgBBBgkkgBBBgk.",
            ".kgBBBgkkgBBBgdsdsgdgBBBgkkgBBBgk.",
            ".kgBBBgkkgBBBgswWsgdgBBBgkkgBBBgk.",
            ".kgbbbgkkgbbbgswWsgdgbbbgkkgbbbgk.",
            ".kgBBBgkkgBBBgswWsgdgBBBgkkgBBBgk.",
            ".kgBBBgkkgBBBgswWsgdgBBBgkkgBBBgk.",
            ".kgBBngkkgBBnggwwwsggBBngkkgBBngk.",
            ".kgbbbgkkgbbbgswWsgdgbbbgkkgbbbgk.",
            ".kgggggkkgdwwwwwwwwwwwwdgkkgggggk.",
            ".kdwwwwwwwssssssssssggggwwwwwwwdk.",
            ".kssssssssddogswWsgdooddssssggggk.",
            ".kdnnnnnnnddddddddddddddnnnnnnndk.",
            ".kssssskksdnnnnnnnnnnnndskksssssk.",
            ".kgBBBgkkgBBBgswWsgdgBBBgkkgBBBgk.",
            ".kgBBBgkkgBBBgswWsgdgBBBgkkgBBBgk.",
            ".kgBBBgkkgBBBgbooyoggBBBgkkgBBBgk.",
            ".kgbbbgkkgbbbggwwwsggbbbgkkgbbbgk.",
            ".kgBBBgkkgBBBgswWsgdgBBBgkkgBBBgk.",
            ".kgBBBgkkgBBBgdsssgdgBBBgkkgBBBgk.",
            ".kgBBngkkgBBngkkkkkkgBBngkkgBBngk.",
            ".kgbbbgkkgbbbgk....kgbbbgkkgbbbgk.",
            ".kgggggkkgggggk....kgggggkkgggggk.",
            "..kkkkk..kkkkk......kkkkk..kkkkk..",
            ".................................."
        };

        private static readonly string[] ProbeArt =
        {
            "..............................",
            "..............k...............",
            ".............kwk..............",
            "............ksssk.............",
            "...........ksssssk............",
            "..........kgggggggk...........",
            "........kkgggggggggkk.........",
            ".......kWWWWWWsWWWWWWk........",
            ".......knnnnnnsnnnnnnk........",
            "........kkkkkkskkkkkk.........",
            "....k........ksk..............",
            "...kRk.....kkkykk.............",
            "...kwk....kdsssgdk............",
            "...kdk...kkswWsgdkk..kkkkkkkk.",
            "...kdk..kooooooooookkssssssssk",
            "...kdk..kywyooyyoadkkgBBBbBngk",
            "..kkdkkkkooooooooookkgBBBbnngk",
            ".kggdggggoooooooooogggBBBbnngk",
            "..kkkkkkkkkswWsgdkkkkgbbbbbbgk",
            "..........kswWsgdk..kgBnnbnngk",
            "..........kssWsgsk..kggggggggk",
            "..........kssssgdsk..kkkkkkkk.",
            ".........ksknbCdkksk..........",
            "........ksk.kkkk..ksk.........",
            ".......ksk.........ksk........",
            "......ksk...........ksk.......",
            ".......k.............k........",
            ".............................."
        };

        private static readonly string[] CollectorArt =
        {
            "................................",
            "................................",
            "...kkkkkkkkkkkkkkkkkkkkkkkkkk...",
            "..ksyyyooooooyyyyyoooooooaagdk..",
            "...kssBcBBBBBBBBBBBBBBBBBBddk...",
            "....kssBcBBBBBBBBBBBBBBBBddk....",
            ".....kssBcBBBBBBBBBBBBBBddk.....",
            "......kssbcbbbbbbbbbbbbddk......",
            ".......kssbcbbbbbbbbbbddk.......",
            "........kssbcbbbbbbbbddk........",
            ".........kssbcbbbbbbddk.........",
            ".....kkkkkkssbcbbbbddkkkkkk.....",
            "....kdsssgdkkswWsgdkkdsssgdk....",
            "....kswWsgdkkswWsgdkkswWsgdk....",
            "....kswWsgdkkbCwwcbkkswWsgdk....",
            "....kswWsgdkkgwwwsgkkswWsgdk....",
            "....koyyoRdkkswWsgdkkoyyoRdk....",
            "....kgwwwsgkkswWsgdkkgwwwsgk....",
            "....kswWdwwwwwwwwwwwwwwdsgdk....",
            "....kswWssssssssssssggggsgdk....",
            "....kswWdnnnnnnnnnnnnnndsgdk....",
            "....kswWsgdkkswWsgdkkswWsgdk....",
            "....kgwwwsgkkswWsgdkkgwwwsgk....",
            "....kswWsgdkkswWsgdkkswWsgdk....",
            "....kdsssgdkkswWsgdkkdsssgdk....",
            "....kdbcCbdkkgwwwsgkkdbcCbdk....",
            ".....kkkkkk.kdsssgdk.kkkkkk.....",
            ".............kkkkkk.............",
            "................................",
            "................................"
        };

        private static readonly string[] CrewedArt =
        {
            "...............................",
            "...............k...............",
            "..............kWk..............",
            "..............kWk..............",
            ".............kWWsk.............",
            ".............kWWsk.............",
            "............ksnbndk............",
            "............knCcbnk............",
            "............kdBBBnk............",
            "............ksgggdk............",
            "............kwWWsgk............",
            "............kwWWsgk............",
            "............kwWWsgk............",
            "...........kdwWWsgdk...........",
            "..........kdswooysSdk..........",
            ".........kdsswWWsgSSdk.........",
            ".....kkkkdssswWWsgSSSdkkkkk....",
            "....kdsssgdsswWWsgSSSdsssgdk...",
            "....kswWsgdgswWWsgSgSswWsgdk...",
            "....kswWsgdgswWWsgSgSswWsgdk...",
            "....kRoyoRdgswWWsgSgSRoyoRdk...",
            "...kdswWsgdoswWWsgSoSswWsgdk...",
            "..kdsgwwwsggswWWsgSgSgwwwsgdk..",
            "..kdsswWsgdgssBBgsSgSswWsgddk..",
            "..kdgswWsgdggsBBgsgggswWsgddk..",
            "..kdgswWsgdggwWWsggggswWsgddk..",
            "..kdgdsssgdggdgcgdgggdsssgddk..",
            "..kdgnbCCbnggbcCcbgggnbCCbndk..",
            "...kkkkkkkkkkkkkkkkkkkkkkkkk...",
            "...............................",
            "..............................."
        };

        private static readonly string[] SoundingArt =
        {
            "...................",
            ".........k.........",
            "........kwk........",
            ".......kwsdk.......",
            ".......kWsgk.......",
            ".......kRogk.......",
            ".......kwsgk.......",
            ".......kWsgk.......",
            ".......knbdk.......",
            ".......kWsgk.......",
            "......ksWsggk......",
            "......koWsgRk......",
            "......kowsgRk......",
            "......kowsgRk......",
            ".....ksowsgRgk.....",
            ".....ksgdnddgk.....",
            "......kkcyckk......",
            ".......koyok.......",
            ".......kRyRk.......",
            "........kok........",
            "........kok........",
            "........kok........",
            ".........k.........",
            "..................."
        };

        private static readonly string[] RocketArt =
        {
            "......ww......",
            ".....wWsg.....",
            ".....wWsg.....",
            "....swWsgd....",
            "....RoyoRd....",
            "....swWsgd....",
            "....sbCcbd....",
            "....swWsgd....",
            "....swWsgd....",
            "..w.swWsgd.s..",
            ".wsgswWsgdsgd.",
            ".oyoswWsgdoRd.",
            ".wsgswWsgdsgd.",
            ".wsgswWsgdsgd.",
            ".wsgswWsgdsgd.",
            "swsdgooyodgsgd",
            "dggdgnssnddgdd",
            ".nn.dggggd.nn.",
            "....nbCCbn...."
        };

        private static readonly string[] FlameArt =
        {
            ".bcWCb.",
            ".cWWWc.",
            "oyWWWyo",
            ".oyWyo.",
            ".RoyoR.",
            "..oyo..",
            "..RoR..",
            "...o..."
        };

        private static readonly string[] SmokeArt =
        {
            "..ss...",
            ".swWsg.",
            "sswssgg",
            "gsSSSgd",
            ".gSggd.",
            "..gd..."
        };

        private static readonly string[] MiniObservatoryArt =
        {
            "..ws.",
            ".wwgd",
            "swwgd",
            "1122d",
            "kykyk"
        };

        private static readonly string[] MiniInstituteArt =
        {
            ".sws.",
            "12c21",
            "wcwcd",
            "sdydg",
            "kdddk"
        };

        private static readonly string[] MiniFusionArt =
        {
            "..C..",
            ".cCcb",
            "gcCbg",
            "w112g",
            "kbbbk"
        };

        private static readonly string[] RenaissanceArt =
        {
            ".....................kkk........",
            ".........kk..........kwk........",
            "........kook.........ksk........",
            ".......kooaak.....kkkkkkkk......",
            "......koRoRoak...koRoRoRaak.....",
            ".....koRoRoRaak.koRoRoRaaadk....",
            "....koRoRoRoaadkRoRoRaRaaaddk...",
            "...kRRRRRRRaaaddkddddddddddddk..",
            "...kwwwwwwwwsssgksssnksssnsggk..",
            "...kwsssnssssssgksscykscynsggk..",
            "...kwssncnssnssgkssssssssssggk..",
            "..kkkkkkkkkkkkkkkkkkkkkkkkkkkk..",
            ".koRoRoRoRoRoRaRaRaRaRaaaaaaddk.",
            "kRRRRRRRRRRRRRRRRaaaaaaaaaaddddk",
            "kwwwwwwwwwwwwwwwwwwsssssSssssggk",
            "kwsnnnsssnnnsssnnnsssnnnsssgggdk",
            "kwnnnnnSnnnnnSnnnnnSnnnnnSsgggdk",
            "kwncynnSnbbbnSnabanSnyybnSsgggdk",
            "kwnbbnnSnnbnnSnaaanSnnbbnSsgggdk",
            "kwnnnnnSnnnnnSnaaanSnnnnnSsgggdk",
            "kSgggggSgggggSnaaanSgggggSgggddk",
            "kdddddddddddkssssssskddddddddddk",
            ".kkkkkkkkkkkkkkkkkkkkkkkkkkkkkk."
        };

        private static readonly string[] ScaffoldArt =
        {
            "...kk...........kk...",
            "...kaaaaaaaaaaaaak...",
            "...kak........kakk...",
            "...kaka......ka.ak...",
            "...ka..ka..ka...ak...",
            ".kkkakkkkaakkkkkakkk.",
            ".kwsssssssssssssssgk.",
            "...kak..kaaka...ak...",
            "...kakaka....ka.ak...",
            "..kkakk........kakkk.",
            ".kwsssssssssssssssgk.",
            ".kdddddddddddddddddk.",
            ".kaggggaknnnkgggagdk.",
            ".kaggggaknnnkgggagdk.",
            ".kkkkkkkkkkkkkkkkkkk."
        };

        public static Sprite RenaissanceHouse(string key, Sprite reference)
        {
            return Scaled(key, RenaissanceArt, reference);
        }

        public static Sprite CivicScaffold(string key, Sprite reference)
        {
            return Scaled("work_" + key, ScaffoldArt, reference);
        }

        private static readonly string[] IndustrialHouseArt =
        {
            "..................kkkk....",
            "..................kSgk....",
            "..................kaak....",
            ".......kkkkkkkkkkkkaakk...",
            "......kSSSSSSSSSSSSggggk..",
            ".....kgggggggggggggggdddk.",
            "....kddddddddddddddddddddk",
            "....kwoaaaaaaaaaaaaaagggdk",
            "....ksnBkannkannkannkaggdk",
            "....kscykabckabckabckaggdk",
            "....kaaaaaaaaaaaaaaaagggdk",
            "....kssssssssssssssssgggdk",
            ".kkkkkkkkkkkkkaaaaaaagggdk",
            "kSSSSSSSSSSSSdknnknnkaggdk",
            "kdddddddddddddkcykbckaggdk",
            "kankankkkkkagdkaaaaaagggdk",
            "kcykcykbbdkagdkggggggddddk",
            "kaaaaaknndkagdkddddddnnnnk",
            "kkkkkkkkkkkkkkkkkkkkkkkkkk"
        };
        public static Sprite IndustrialHouse(string key, Sprite reference) { return Scaled(key, IndustrialHouseArt, reference); }

        private static readonly string[] PowerArt =
        {
            ".....kkkk....................",
            ".....kRak....kkkk............",
            ".....kwsk....kRak............",
            ".....kwsk....kwsk............",
            ".....kRak....kwsk............",
            ".....kRak....kRak............",
            ".....ksgk....kRak............",
            ".....ksgk....ksgk.....k......",
            ".....ksgk....ksgk...kkSkk....",
            ".....ksgk....ksgk.....k......",
            "....kwsggk..kwsggk..kkSkk....",
            "....kwsggk..kwsggk...kdk.....",
            "....kwsggk..kwsggk...kdk.....",
            "..kkkkkkkkkkkkkkkkkk.kdk.....",
            ".kSSSSSSSSSSSSSSSSggkkdk.....",
            "kggggggggggggggggggddkkdk....",
            "kddddddddddddddddddddkkkkkkkk",
            "ksaaaaaaaskkkkkkaagdkksgksgkk",
            "ksnBsnBaskkyyykaagdkksgksgkk.",
            "kscyscyaskkyykaaagdkksgksgkk.",
            "ksaaaaaaskkyyykaagdkksgksgkk.",
            "ksnBsnBaskkkykaaagdkksgksgkk.",
            "kscysbcaskkykaaaagdkksgksgkk.",
            "kgggggggggggggggggddkdddddddk",
            "kkkkkkkkkkkkkkkkkkkkkkkkkkkkk"
        };
        public static Sprite Power(Sprite reference) { return Scaled("industry_Power", PowerArt, reference); }
        public static Sprite PowerMini() { return Fixed("mini_Power", new[] { ".1.1.", ".s.s.", "kkkkk", "kayak", "kkkkk" }, 5, 5); }

        private static readonly string[] MillArt =
        {
            ".....................kkkk.....",
            ".....................kggk.....",
            "......kkkkkk.........kRgk.....",
            ".....kSSSSggk........ksgk.....",
            "....kddddddddk.......ksgk.....",
            "....ksSSSSggdk.......ksgk.....",
            "....ksssssggdk.......ksgk.....",
            "....kddddddddkkkkkkkkksgk.....",
            "....kwSSSSggdkssssssskggk.....",
            "....kwSSSSggdkkkkkkkkksgk.....",
            "...kwssSSSgggdk......ksgk.....",
            "...kwssSSSgggdk.....kwsggk....",
            "..kwsssSSSggggdk....kwsggk....",
            "..kddddddddddddk....kwsggk....",
            "..kSgkSgkkSgkSgk..kkkkkkkkkk..",
            "..kSgkSgkkSgkSgk.kSSSSSSSSggk.",
            ".kkkkkkkkkkkkkkkkggggggggggddk",
            "kSSSSSSSSSSSSSSSkddddddddddddk",
            "kdddddddddddddddkaaaaaanBsnBdk",
            "kaakkkkkkkkkkaagkaaaaaabcsbcdk",
            "kaknRRRRRRRnkaggksSSSSSSSSggdk",
            "kakRooyyyooRkaggkdggggggggdddk",
            "kdkoyyWWyyokgggdknnnnnnnnnnnk.",
            "kkkkkkkkkkkkkkkkkkkkkkkkkkkkkk"
        };
        public static Sprite Mill(Sprite reference) { return Scaled("industry_Mill", MillArt, reference); }
        public static Sprite MillMini() { return Fixed("mini_Mill", new[] { "..k.k", ".s1.k", "k12kk", "koyok", "kkkkk" }, 5, 5); }

        private static readonly string[] FactoryArt =
        {
            ".......................kkkk..",
            ".......................kSgk..",
            ".......................kagk..",
            ".......................kagk..",
            "........kk.......kk....kagkk.",
            "......kkwk.....kkwk....kagwk.",
            "....kkssck...kkssck...kkssck.",
            "..kksssbck.kksssbck.kksssbck.",
            "kkSSSSSbbkkSSSSSbbkkSSSSSbbkk",
            "kdddddddddddddddddddddddddddk",
            "kassssssasssssssasssssssaggdk",
            "kanBnBnBanBnBnBanBnBnBnBaggdk",
            "kabcbcbcabcbcbcabcbcbcbcaggdk",
            "kaaaaaaaaaaaaaaaaaaaaaaaaggdk",
            "ksssssssssssssssssssssssgggdk",
            "kaakkkkkkkkaakkkkkkkkaaagggdk",
            "kakSSSSSSSgkkSSSSSSSgkaagggdk",
            "kakgggggggdkkgggggggdkaagggdk",
            "kakSSSSSSSgkkSSSSSSSgknkgggdk",
            "kakgggggggdkkgggggggdkbkgggdk",
            "kdkdddddddnkkdddddddnknkddddk",
            "kkkkkkkkkkkkkkkkkkkkkkkkkkkkk"
        };
        public static Sprite Factory(Sprite reference) { return Scaled("industry_Factory", FactoryArt, reference); }
        public static Sprite FactoryMini() { return Fixed("mini_Factory", new[] { "....a", ".k.ka", "k1k1k", "kacak", "kkkkk" }, 5, 5); }

        public static Sprite GetBase() { return Get("base", LaunchArt.Draw(0,LaunchArt.Ready)); }
        public static Sprite GetSounding() { return Get("sounding", SoundingArt); }
        public static Sprite GetRocket() { return Get("rocket", RocketArt); }
        public static Sprite GetFlame() { return Get("flame", FlameArt); }
        public static Sprite GetSmoke() { return Get("smoke", SmokeArt); }

        public static Sprite CreateBaseBuildingSprite(Sprite reference)
        {
            return Scaled("base_building_main", LaunchArt.Draw(0,LaunchArt.Ready), reference);
        }

        public static Sprite CreateBaseConstructionSprite(Sprite reference)
        {
            return Scaled("base_building_construction", BaseConstructionArt, reference);
        }

        public static Sprite CreateBaseRuinSprite(Sprite reference)
        {
            return Scaled("base_building_ruin", BaseRuinArt, reference);
        }

        public static Sprite CreateBaseMiniSprite()
        {
            return Fixed("base_building_mini", new[]{".1.W.",".0.W.",".2WPV","HWQWH","DYNYD"}, 5, 5);
        }

        public static Sprite CreateModernHouseSprite(string key, Sprite reference)
        {
            return Scaled(key, ModernHouseArt, reference);
        }

        public static Sprite CreateHighriseSprite(string key, Sprite reference)
        {
            return Scaled(key, HighriseArt, reference);
        }

        public static Sprite CreateFusionTowerSprite(string key, Sprite reference)
        {
            return Scaled(key, FusionTowerArt, reference);
        }

        public static Sprite CreateObservatorySprite(Sprite reference)
        {
            return Scaled("observatory_main", ObservatoryArt, reference);
        }

        public static Sprite CreateResearchInstituteSprite(Sprite reference)
        {
            return Scaled("research_institute_main", ResearchInstituteArt, reference);
        }

        public static Sprite CreateFusionLabSprite(Sprite reference)
        {
            return Scaled("fusion_lab_main", FusionLabArt, reference);
        }

        public static Sprite CreateObservatoryMiniSprite()
        {
            return Fixed("observatory_mini", MiniObservatoryArt, 5, 5);
        }

        public static Sprite CreateResearchInstituteMiniSprite()
        {
            return Fixed("research_institute_mini", MiniInstituteArt, 5, 5);
        }

        public static Sprite CreateFusionLabMiniSprite()
        {
            return Fixed("fusion_lab_mini", MiniFusionArt, 5, 5);
        }

        public static Sprite GetKind(string kind)
        {
            switch (kind)
            {
                case SpacecraftKind.Freighter:return Get("freighter",new[]{
                    ".....NQN.....","....NMIMN....","...NQLLLQN...","..NVDMMMDDN..",
                    ".N01HMQMH10N.",".N12HMQMH21N.",".NDDHVQVHDDN.",".N01HMQMH10N.",
                    ".N12HMQMH21N.",".NDDHVQVHDDN.",".N01HMQMH10N.",".N12HMQMH21N.",
                    "..NDHHVHHND..","...NLLNLLN...","....F...F...."});
                case SpacecraftKind.Frigate:return Get("frigate",new[]{
                    "......P......",".....NQN.....",".....MPM.....","....NMIMN....",
                    "....NMLMN....","....QHLHQ....","...NQHFHQN...","..NNVMIMVNN..",
                    "..MHHVQVHHM..",".NMVYHVHYVMN.",".QMMNNVNNMMQ.",".DHHNMIMNHHD.",
                    ".NLLNNDNNLLN.","..FF..L..FF..","......F......"});
                case SpacecraftKind.Cruiser:return Get("cruiser",new[]{
                    ".....Q.Q.....","....NVIVN....","....NMIMN....","....QLDLQ....",
                    "...NMVQVNM...","..NNMQPQMNN..","..QHVLLLVHQ..",".NMMHHVHHMMN.",
                    "..MHYVQVYHM..",".QMHVDHDVHMQ.",".IHFQQMQQFHI.",".DMMVHHHVMMD.",
                    ".NHHDNQNDHHN.",".NLLNLLLNLLN.","..FF..F..FF.."});
                case SpacecraftKind.Battleship:return Get("battleship",new[]{
                    ".....Q.Q.....","....NVIVN....","...DNMQMND...","...QHHMHHQ...",
                    "..NQMVQVMQN..","..MHFQLQFHM..",".QQMVHHHVMQQ.",".VHMVQPQVMHV.",
                    "NHVHVLLLVHVHN","NIMHYVMVYHMIN","NVFHQQMQQHFVN","NDMMDHHHDMMDN",
                    "NYVHNVMVNHVYN","NLNLLNQNLLNLN",".F.FFLILFF.F.",".....FLF....."});
                case SpacecraftKind.Lander:return Get("landing_ship",new[]{
                    "....NHHHN....","...NQIIIQN...","..NQQLLLQQN..","..QVVHHHVVQ..",
                    ".NMIHDVDHIMN.",".QIHQMMMQHIQ.",".HMHVIQIVHMH.",".NFHQMMMQHFN.",
                    ".HMHVIQIVHMH.",".QIHQMMMQHIQ.",".HMMVHHHVMMH.",".NYYNDDDNYYN.",
                    "..NNLLNLLNN..","....FF.FF...."});
                case SpacecraftKind.Fighter: return Get("orbital_fighter",new[]{
                    ".....W.....","....sWs....","....sCs....","...sbcbs...","..wsbcbsw..",
                    ".wsSbbbSsw.","wsSbSWSbSsw","bb.SwWwS.bb","...B...B...","...c...c..."});
                case SpacecraftKind.Cannon: case SpacecraftKind.Missile:
                case SpacecraftKind.Satellite: return Get("satellite", SatelliteArt);
                case SpacecraftKind.Station: return Get("station", StationArt);
                case SpacecraftKind.Probe: return Get("probe", ProbeArt);
                case SpacecraftKind.Collector: return Get("collector", CollectorArt);
                case SpacecraftKind.Colony:
                case SpacecraftKind.Crewed: return Get("crewed", CrewedArt);
                case SpacecraftKind.Sounding: return GetSounding();
                default: return GetBase();
            }
        }

        internal static Sprite Military(string key,string[] art)
        {
            var s=Get(key,art);
            return Sprite.Create(s.texture,s.rect,new Vector2(.5f,.5f),1f);
        }

        private static Sprite Get(string key, string[] art)
        {
            Sprite sprite;
            if (Cache.TryGetValue(key, out sprite) && sprite != null) return sprite;
            int width = 0;
            for (int i = 0; i < art.Length; i++)
                if (art[i].Length > width) width = art[i].Length;
            int height = art.Length;
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = "GalaxyIcon_" + key;
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags = HideFlags.HideAndDontSave;
            Color32[] pixels = new Color32[width * height];
            Color32 clear = new Color32(0, 0, 0, 0);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = clear;
            for (int y = 0; y < height; y++)
            {
                string row = art[y];
                for (int x = 0; x < row.Length && x < width; x++)
                {
                    Color32 color;
                    if (!Palette.TryGetValue(row[x], out color)) continue;
                    pixels[(height - 1 - y) * width + x] = color;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 16f);
            sprite.name = "GalaxyIcon_" + key;
            Cache[key] = sprite;
            return sprite;
        }

        internal static Sprite Procedural(string key, string[] art, Sprite reference)
        {
            // Keep one art pixel per atlas pixel. WorldBox applies the
            // footprint scale to both the coloured sprite and its shadow.
            return Scaled(key, art, reference);
        }

        // Only building sprites go through WorldBox's kingdom recoloring pass.
        // HUD art uses the neutral preview palette instead of raw mask colors.
        private static bool BuildingPixel(char symbol,out Color32 color)
        {
            switch(symbol){
                case '0':color=Toolbox.color_magenta_0;return true;
                case '1':color=Toolbox.color_magenta_1;return true;
                case '2':color=Toolbox.color_magenta_2;return true;
                case '3':color=Toolbox.color_magenta_3;return true;
                case '4':color=Toolbox.color_magenta_4;return true;
                default:return Palette.TryGetValue(symbol,out color);
            }
        }

        private static Sprite Scaled(string key, string[] art, Sprite reference)
        {
            Sprite cached;
            if (Cache.TryGetValue(key, out cached) && cached != null) return cached;
            if (reference == null) return null;
            int width = Mathf.Max(1, Mathf.RoundToInt(reference.rect.width));
            int height = Mathf.Max(1, Mathf.RoundToInt(reference.rect.height));
            int artWidth = 0;
            for (int i = 0; i < art.Length; i++)
                if (art[i].Length > artWidth) artWidth = art[i].Length;
            if (artWidth < 1) artWidth = 1;
            // Keep every source pixel and the original world-space bounds.
            int density = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(
                (float)artWidth / width, (float)art.Length / height)));
            width *= density;
            height *= density;
            bool lot=key.Contains(":lot:");
            if(lot) { width=artWidth; height=art.Length; density=1; }
            int scale = Mathf.Min(width / artWidth, height / art.Length);
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = "GalaxyIcon_" + key;
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags = HideFlags.HideAndDontSave;
            Color32[] pixels = new Color32[width * height];
            Color32 clear = new Color32(0, 0, 0, 0);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = clear;
            int offsetX = (width - artWidth * scale) / 2;
            int offsetY = (height - art.Length * scale) / 2;

            for (int y = 0; y < art.Length; y++)
            {
                string row = art[y];
                for (int x = 0; x < row.Length; x++)
                {
                    Color32 color;
                    if (!BuildingPixel(row[x], out color)) continue;
                    for (int sy = 0; sy < scale; sy++)
                    {
                        for (int sx = 0; sx < scale; sx++)
                        {
                            int dx = offsetX + x * scale + sx;
                            int dy = offsetY + (art.Length - 1 - y) * scale + sy;
                            if (dx < 0 || dy < 0 || dx >= width || dy >= height) continue;
                            pixels[dy * width + dx] = color;
                        }
                    }
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            Vector2 pivot = new Vector2(reference.pivot.x / reference.rect.width,
                reference.pivot.y / reference.rect.height);
            pivot.x = Mathf.Clamp01(pivot.x);
            pivot.y = Mathf.Clamp01(pivot.y);
            if(lot) pivot=new Vector2(.5f,BuildingArt.PlanDensity(artWidth)/(float)height);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), pivot,
                lot?1f:reference.pixelsPerUnit * density);
            sprite.name = "GalaxyIcon_" + key;
            Cache[key] = sprite;
            return sprite;
        }

        private static Sprite Fixed(string key, string[] art, int width, int height)
        {
            Sprite cached;
            if (Cache.TryGetValue(key, out cached) && cached != null) return cached;
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = "GalaxyIcon_" + key;
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.hideFlags = HideFlags.HideAndDontSave;
            Color32[] pixels = new Color32[width * height];
            Color32 clear = new Color32(0, 0, 0, 0);
            for (int i = 0; i < pixels.Length; i++) pixels[i] = clear;
            for (int y = 0; y < art.Length && y < height; y++)
            {
                string row = art[y];
                for (int x = 0; x < row.Length && x < width; x++)
                {
                    Color32 color;
                    if (!BuildingPixel(row[x], out color)) continue;
                    pixels[(height - 1 - y) * width + x] = color;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height),
                new Vector2(0.5f, 0.5f), 16f);
            sprite.name = "GalaxyIcon_" + key;
            Cache[key] = sprite;
            return sprite;
        }

        private static Dictionary<char, Color32> BuildPalette()
        {
            Dictionary<char, Color32> p = new Dictionary<char, Color32>();
            // Fusion palette: graphite structure, ceramic cladding, blue conduits and warm windows.
            // Sunlit concrete, diffuse facade, return wall, recessed edge.
            p['0'] = new Color32(253, 177, 100, 255);
            p['1'] = new Color32(220, 123, 68, 255);
            p['2'] = new Color32(178, 81, 56, 255);
            p['3'] = new Color32(132, 63, 49, 255);
            p['4'] = new Color32(89, 48, 45, 255);
            p['P'] = new Color32(244, 243, 233, 255);
            p['Q'] = new Color32(218, 220, 214, 255);
            p['M'] = new Color32(177, 188, 191, 255);
            p['V'] = new Color32(116, 137, 152, 255);
            p['K'] = new Color32(20, 25, 37, 255);
            p['N'] = new Color32(31, 39, 56, 255);
            p['D'] = new Color32(48, 63, 83, 255);
            p['H'] = new Color32(81, 104, 129, 255);
            p['J'] = new Color32(151, 177, 195, 255);
            p['I'] = new Color32(213, 227, 232, 255);
            p['F'] = new Color32(48, 128, 209, 255);
            p['L'] = new Color32(98, 216, 255, 255);
            p['Y'] = new Color32(255, 184, 103, 255);
            p['r'] = new Color32(113, 68, 55, 255);
            p['t'] = new Color32(191, 162, 124, 255);
            p['k'] = new Color32(38, 37, 42, 255);
            p['n'] = new Color32(57, 56, 62, 255);
            p['d'] = new Color32(81, 81, 86, 255);
            p['g'] = new Color32(112, 111, 108, 255);
            p['S'] = new Color32(146, 143, 131, 255);
            p['s'] = new Color32(182, 178, 162, 255);
            p['w'] = new Color32(217, 211, 186, 255);
            p['W'] = new Color32(242, 233, 206, 255);
            p['B'] = new Color32(65, 73, 88, 255);
            p['b'] = new Color32(89, 110, 121, 255);
            p['c'] = new Color32(137, 165, 164, 255);
            p['C'] = new Color32(192, 206, 191, 255);
            p['a'] = new Color32(147, 110, 80, 255);
            p['R'] = new Color32(160, 85, 66, 255);
            p['o'] = new Color32(197, 134, 82, 255);
            p['y'] = new Color32(224, 189, 121, 255);
            return p;
        }
    }
}

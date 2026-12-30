using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
namespace NR.CustomMusic;
[BepInPlugin(Guid, Name, Version)]
public sealed class Plugin : BasePlugin
{
    public const string Guid = "nr.room.music";
    public const string Name = "Custom Music";
    public const string Version = "1.3.4";
    internal static ManualLogSource Logger;
    internal static ConfigEntry<string> MusicFolder;
    internal static ConfigEntry<string> Playlists;
    internal static ConfigEntry<bool> ReplaceOriginal;
    internal static ConfigEntry<bool> DisableOriginalMusic;
    internal static ConfigEntry<float> Weight;
    internal static ConfigEntry<bool> Verbose;
    internal static bool LegacyMute=>System.Environment.GetEnvironmentVariable("NR_ROOM_VANILLA")==null&&DisableOriginalMusic.Value;
    internal static bool LegacyReplace=>System.Environment.GetEnvironmentVariable("NR_ROOM_VANILLA")==null&&ReplaceOriginal.Value;
    public override void Load()
    {
        if(System.Environment.GetEnvironmentVariable("NR_ROOM_MUSIC")!="1")return;
        var digest=System.Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.IO.File.ReadAllBytes(GetType().Assembly.Location)));
        LocalRoom.RoomAddons.Music=digest;
        Logger = Log;
        MusicFolder = Config.Bind("General", "MusicFolder", "CustomMusic",
            "Папка с треками (.mp3 / .ogg / .wav). Подпапки Garage, Cruise и т. д. привязаны к плейлистам. Относительный путь считается от папки игры.");
        Playlists = Config.Bind("General", "Playlists", "Cruise,Meetspot,Garage,Race",
            "В какие плейлисты добавлять треки из корня папки MusicFolder, через запятую. " +
            "Доступны: Loading, Garage, Meetspot, Cruise, Race, RaceWin, RaceLoss, MainMenu");
        ReplaceOriginal = Config.Bind("General", "ReplaceOriginal", false,
            "true = в плейлистах с добавленными треками играют только твои треки.");
        DisableOriginalMusic = Config.Bind("General", "DisableOriginalMusic", false,
            "true = отключить штатные треки во всех плейлистах. Если своих треков нет, музыка не играет. Требуется перезапуск игры.");
        var shuffleTracks = Config.Bind("General", "ShuffleTracks", true,
            "Плейлисты со своими треками перемешиваются без весов и повторов до конца круга. Требуется перезапуск игры.");
        Weight = Config.Bind("General", "Weight", 1f,
            "Вес трека при штатном выборе игры, когда ShuffleTracks выключен.");
        Verbose = Config.Bind("Debug", "Verbose", false,
            "Подробный лог для отладки.");
        string folder = System.Environment.GetEnvironmentVariable("NR_ROOM_LIBRARY") ?? MusicFolder.Value;
        if (!Path.IsPathRooted(folder))
            folder = Path.Combine(Paths.GameRootPath, folder);
        if (LegacyMute)
            Logger.LogInfo("Original soundtrack disabled in all playlists.");
        if (shuffleTracks.Value)
        {
            var harmony = new Harmony(Guid + ".shuffle");
            try
            {
                harmony.PatchAll(typeof(PlaybackShuffle));
                Logger.LogInfo("Equal-chance shuffle enabled for playlists with custom tracks.");
            }
            catch (Exception e)
            {
                harmony.UnpatchSelf();
                Logger.LogWarning($"Could not enable shuffle. Using the game's track selection: {e}");
            }
        }
        ClassInjector.RegisterTypeInIl2Cpp<CustomMusicBehaviour>();
        var behaviour = AddComponent<CustomMusicBehaviour>();
        behaviour.Init(folder);
        Logger.LogInfo($"{Name} {Version} loaded. Music folder: {folder}");
    }
}

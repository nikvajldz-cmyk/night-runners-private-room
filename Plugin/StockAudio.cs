extern alias il;
using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using PlanetJem.Audio;
using PlanetJem.Core;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;


// Playlist handling adapted from Custom Music, skvich (MIT).
namespace PrivateRoomAudio;
public sealed class StockAudio:MonoBehaviour {
 public StockAudio(IntPtr ptr):base(ptr){}
 float next;
 public void Update(){
  if(Time.unscaledTime<next)return;
  next=Time.unscaledTime+1;
  if(library_ is null||library_.WasCollected||!library_){
    var found=Resources.FindObjectsOfTypeAll(Il2CppType.Of<MusicLibrary>());
    if(found.Length==0)return;
    library_=found[0].Cast<MusicLibrary>();mutedLibrary_=false;
  }
  MuteOriginalSoundtrack();
 }
 private const int FirstCustomId=100000;
 private MusicLibrary library_;
 private AudioClip silentOriginalClip_;
 private bool mutedLibrary_;
 private const string SilentOriginalGuid = "8be55c97640d42fcb877cde924660404";

    private void MuteOriginalSoundtrack()
    {
        var cache = ResourceProvider.assets_;
        if (cache == null)
            return;

        if (silentOriginalClip_ == null)
        {
            silentOriginalClip_ = AudioClip.Create("NR.CustomMusic Silence", 44100, 1, 44100, false);
            silentOriginalClip_.hideFlags = (HideFlags)HideFlags.DontUnloadUnusedAsset;
        }
        if (!cache.ContainsKey(SilentOriginalGuid))
        {
            var operation = Addressables.ResourceManager.CreateCompletedOperation<AudioClip>(silentOriginalClip_, string.Empty);
            AsyncOperationHandle handle = operation;
            cache.Add(SilentOriginalGuid, new ResourceProvider.AssetEntry(handle) { RefCount = 1 });
        }

        if (mutedLibrary_)
            return;

        var all = library_.AllTracks;
        if (all == null || all.Count == 0)
            return;

        // Прямой запрос TrackId, например в фоторежиме, обходит плейлист.
        var lookup = library_.musicAssets_;
        for (int i = 0; i < all.Count; i++)
        {
            var entry = all[i];
            if ((int)entry.TrackId >= FirstCustomId || entry.Clip == null)
                continue;

            entry.Clip = new AssetReferenceAudioClip(SilentOriginalGuid);
            if (lookup != null && lookup.ContainsKey(entry.TrackId))
                lookup[entry.TrackId] = entry;
        }

        foreach (var name in Enum.GetValues<PlaylistName>())
            if (GetPlaylist(library_, name)?.Tracks is { } tracks)
                RemoveOriginalTracks(tracks, name);

        mutedLibrary_ = true; UnityEngine.Debug.Log("Private Room stock music disabled");
    }

    private static void RemoveOriginalTracks(il::Il2CppSystem.Collections.Generic.List<MusicTrack> tracks, PlaylistName name)
    {
        int originalCount = tracks.Count;
        for (int i = originalCount - 1; i >= 0; i--)
            if ((int)tracks[i].TrackId < FirstCustomId)
                tracks.RemoveAt(i);

        int removed = originalCount - tracks.Count;
        if (removed > 0)
            UnityEngine.Debug.Log($"Playlist {name}: removed {removed} original track(s).");
    }

    private static MusicPlaylist GetPlaylist(MusicLibrary library, PlaylistName name) => name switch
    {
        PlaylistName.Loading => library.Loading,
        PlaylistName.Garage => library.Garage,
        PlaylistName.Meetspot => library.Meetspot,
        PlaylistName.Cruise => library.Cruise,
        PlaylistName.Race => library.Race,
        PlaylistName.RaceWin => library.RaceWin,
        PlaylistName.RaceLoss => library.RaceLoss,
        PlaylistName.MainMenu => library.MainMenu,
        _ => null,
    };
}

internal enum PlaylistName
{
    Cruise,
    Meetspot,
    Garage,
    Race,
    RaceWin,
    RaceLoss,
    MainMenu,
    Loading,
}

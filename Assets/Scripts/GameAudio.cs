using UnityEngine;

// The player's sound settings (Settings > Audio). Each volume is 0..1 and is kept between sessions.
//   Master   everything
//   Music    the background music only (and the soundtrack of the opening and story films, which is music)
//   Sfx      gunshots, blows, explosions, pickups, clicks: everything SoundFX plays
//   Voice    spoken lines (Voice.cs)
// Master goes through AudioListener.volume; the other three scale their own sources, so lowering one never touches the others.
public static class GameAudio
{
    public static float Master = 0.8f, Music = 1f, Sfx = 1f, Voice = 1f;
    public static bool Subtitles = true;

    public static void Load()
    {
        Master = Mathf.Clamp01(PlayerPrefs.GetFloat("volume", 0.8f));
        Music = Mathf.Clamp01(PlayerPrefs.GetFloat("volumeMusic", 1f));
        Sfx = Mathf.Clamp01(PlayerPrefs.GetFloat("volumeSfx", 1f));
        Voice = Mathf.Clamp01(PlayerPrefs.GetFloat("volumeVoice", 1f));
        Subtitles = PlayerPrefs.GetInt("subtitles", 1) == 1;
        AudioListener.volume = Master;
    }

    public static void Save()
    {
        AudioListener.volume = Master;
        PlayerPrefs.SetFloat("volume", Master);
        PlayerPrefs.SetFloat("volumeMusic", Music);
        PlayerPrefs.SetFloat("volumeSfx", Sfx);
        PlayerPrefs.SetFloat("volumeVoice", Voice);
        PlayerPrefs.SetInt("subtitles", Subtitles ? 1 : 0);
        PlayerPrefs.Save();
    }

    // A film's sound does not pass through the AudioListener, so its volume is set by hand.
    public static float Film => Master * Music;
}

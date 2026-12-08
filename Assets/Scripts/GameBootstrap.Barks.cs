using System.Collections;
using UnityEngine;

// What the hero says out loud: arriving in a stage, on some level-ups, when a guardian falls.
// Recordings are Resources/Voice/<hero>_<moment> (brute_start, siren_boss ...); a line without one is shown as a subtitle only.
public partial class GameBootstrap
{
    static readonly string[][] HeroLines =
    {
        //            start                                                   level                              boss
        new[] { "Somebody's paying for her. Might as well start here.", "Still standing. Keep them coming.", "That one was for her." },                          // Brute
        new[] { "Eyes up. Clear this street, then the next one.", "Old dog. New tricks.", "My kids deserved better than this. So does everyone else's." },      // Veteran
        new[] { "I opened this door. I will close every last one.", "Recalibrated. Better.", "One more piece of his evidence, gone." },                          // Doctor
        new[] { "Ten years they called me crazy. Look around.", "Oh, I like that.", "Told you they were real." },                                                // Siren
    };

    void HeroSays(int moment)
    {
        if (!Stats || Stats.hero == null || !ui) return;
        string file = Stats.hero.modelFile;
        int who = file == "Brute" ? 0 : file == "Veteran" ? 1 : file == "Doctor" ? 2 : file == "Siren" ? 3 : -1;
        if (who < 0) return;
        string key = file.ToLower() + (moment == 0 ? "_start" : moment == 1 ? "_level" : "_boss");
        ui.Say(key, file, HeroLines[who][moment], Color.white);
    }

    IEnumerator HeroSaysSoon(int moment, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (!InTown) HeroSays(moment);
    }
}

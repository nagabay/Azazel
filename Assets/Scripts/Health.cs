using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Health : MonoBehaviour
{
    public float maxHealth = 100f;
    public float armor;                 // damage reduction: armor / (armor + 300)
    public bool showDamageNumbers;
    public bool isPlayer;
    public float damageTakenMultiplier = 1f;   // 0 = can't be hurt (Combat Roll), 0.7 = War Cry
    public float Current { get; private set; }
    public bool IsDead { get; private set; }

    public event Action<Health> OnDeath;
    public event Action<float, float> OnChanged;

    readonly List<Material> mats = new List<Material>();
    readonly List<Color> baseColors = new List<Color>();
    Coroutine flash;

    void Awake() => Current = maxHealth;

    void Start()
    {
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))   // hidden clothes too: they can be put on later
        {
            if (!r.enabled) continue;
            foreach (Material m in r.materials)
            {
                if (!m.HasProperty("_Color") && !m.HasProperty("_BaseColor")) continue;
                mats.Add(m);
                baseColors.Add(m.color);
            }
        }
    }

    public void SetMax(float value)
    {
        maxHealth = value;
        Current = value;
        IsDead = false;
        OnChanged?.Invoke(Current, maxHealth);
    }

    public void SetMaxKeepRatio(float value)
    {
        float ratio = maxHealth > 0f ? Current / maxHealth : 1f;
        maxHealth = value;
        Current = Mathf.Clamp(value * ratio, 1f, value);
        OnChanged?.Invoke(Current, maxHealth);
    }

    public void Heal(float amount)
    {
        if (IsDead) return;
        Current = Mathf.Min(maxHealth, Current + amount);
        OnChanged?.Invoke(Current, maxHealth);
    }

    public void TakeDamage(float amount, bool crit = false)
    {
        if (IsDead) return;
        if (armor > 0f) amount *= 300f / (300f + armor);
        amount *= damageTakenMultiplier;
        if (amount <= 0f) return;
        Current = Mathf.Max(0f, Current - amount);
        OnChanged?.Invoke(Current, maxHealth);

        if (showDamageNumbers || isPlayer) DamageText.Spawn(transform.position, amount, crit, isPlayer);
        if (isPlayer) SoundFX.Play(SoundFX.Hurt, transform.position, 0.6f);

        if (mats.Count > 0)
        {
            if (flash != null) StopCoroutine(flash);
            flash = StartCoroutine(Flash());
        }

        if (Current <= 0f)
        {
            IsDead = true;
            OnDeath?.Invoke(this);
        }
        else
        {
            CharacterAnimator anim = GetComponent<CharacterAnimator>();
            if (anim && !isPlayer) anim.PlayHit();
        }
    }

    IEnumerator Flash()
    {
        for (int i = 0; i < mats.Count; i++)
            if (mats[i]) mats[i].color = Color.Lerp(baseColors[i], new Color(1f, 0.25f, 0.2f), 0.7f);
        yield return new WaitForSecondsRealtime(0.1f);
        Restore();
    }

    void Restore()
    {
        for (int i = 0; i < mats.Count; i++)
            if (mats[i]) mats[i].color = baseColors[i];
        flash = null;
    }

    // A flash cut short (the hero taken through a portal, the game paused) must not leave the figure red.
    void OnDisable() { if (flash != null) Restore(); }
}

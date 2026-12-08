using UnityEngine;
using UnityEngine.UI;

// The skill tree page of the character screen. I opens the character screen; the tabs at the top (or K) switch between
// the hero with his gear and the skills he is learning. Each hero has his own three branches.
public partial class GameUI
{
    bool skillsTab;
    TreeNode hoverNode;
    TreeBranch hoverBranch;

    public void OpenSkills()
    {
        if (!game.InGame || MenuOpen) return;
        skillsTab = true;
        if (!InventoryOpen) OpenInventory(); else BuildInventory();
    }

    // The two tabs across the top of the character screen.
    void CharacterTabs(RectTransform root)
    {
        void Tab(string label, string key, float x, bool on, System.Action go)
        {
            RectTransform t = UIKit.Panel(root, label, new Vector2(0.5f, 1f), new Vector2(x, -48f), new Vector2(300f, 64f),
                on ? new Color(0.2f, 0.12f, 0.08f, 0.96f) : new Color(0.07f, 0.08f, 0.11f, 0.92f));
            UIKit.AddOutline(t, on ? UIKit.Ember : UIKit.BorderDim);
            t.gameObject.AddComponent<Button>().onClick.AddListener(() => go());
            UIKit.TextAt(t, label, new Vector2(0.5f, 0.5f), new Vector2(-12f, 0f), new Vector2(240f, 50f), 30, TextAnchor.MiddleCenter, on ? UIKit.Gold : UIKit.TextMuted);
            UIKit.MetaAt(t, key, new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(40f, 30f), 15, TextAnchor.MiddleCenter, UIKit.TextMuted);
        }
        SkillTree tree = game.Stats ? game.Stats.Tree : null;
        int free = tree ? tree.Unspent : 0;
        Tab("CHARACTER", "I", -160f, !skillsTab, () => { skillsTab = false; BuildInventory(); });
        Tab(free > 0 ? $"SKILLS  ({free})" : "SKILLS", "K", 160f, skillsTab, () => { skillsTab = true; BuildInventory(); });
    }

    void BuildSkills(RectTransform root)
    {
        PlayerStats s = game.Stats;
        SkillTree tree = s ? s.Tree : null;
        if (!tree) { UIKit.TextAt(root, "No skills yet.", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600f, 60f), 30, TextAnchor.MiddleCenter); return; }
        HeroDef h = s.hero;

        Image veil = root.GetComponent<Image>();
        if (veil) veil.color = new Color(0.02f, 0.015f, 0.02f, 0.97f);
        UIKit.TitleAt(root, s.DisplayName.ToUpper() + "  ·  " + h.name, new Vector2(0.5f, 1f), new Vector2(0f, -115f), new Vector2(1400f, 50f), 34, TextAnchor.MiddleCenter, Color.white);
        UIKit.TextAt(root, $"Level {s.level}     Points to spend:  {tree.Unspent}     Spent:  {tree.Spent}", new Vector2(0.5f, 1f), new Vector2(0f, -152f), new Vector2(1400f, 32f), 22, TextAnchor.MiddleCenter,
            tree.Unspent > 0 ? UIKit.Gold : UIKit.TextMuted);

        TreeBranch[] branches = tree.Branches;
        for (int b = 0; b < branches.Length; b++)
        {
            TreeBranch br = branches[b];
            float x = (b - 1) * 520f;
            int spentHere = tree.SpentIn(br);
            RectTransform col = UIKit.Card(root, br.name, new Vector2(0.5f, 0.5f), new Vector2(x, -15f), new Vector2(480f, 660f), new Color(0.05f, 0.055f, 0.08f, 0.94f), new Color(br.color.r, br.color.g, br.color.b, 0.55f));
            UIKit.TitleAt(col, br.name, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(440f, 46f), 34, TextAnchor.MiddleCenter, br.color);
            UIKit.TextAt(col, br.motto, new Vector2(0.5f, 1f), new Vector2(0f, -78f), new Vector2(440f, 28f), 18, TextAnchor.MiddleCenter, UIKit.TextMuted);
            UIKit.MetaAt(col, $"{spentHere} POINTS", new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(440f, 22f), 14, TextAnchor.MiddleCenter, br.color);

            // The spine that joins the tiers, lit as far as the branch has grown.
            for (int t = 0; t < 3; t++)
            {
                bool lit = spentHere >= SkillTrees.TierNeeds[t + 1];
                RectTransform line = UIKit.Panel(col, "Line", new Vector2(0.5f, 1f), new Vector2(0f, -252f - t * 135f), new Vector2(6f, 40f),
                    lit ? br.color : new Color(0.2f, 0.22f, 0.27f));
                line.GetComponent<Image>().raycastTarget = false;
            }

            foreach (TreeNode n in br.nodes)
            {
                TreeNode node = n;
                int rank = tree.Rank(n.id);
                bool open = tree.Unlocked(br, n);
                bool can = tree.CanSpend(br, n);
                bool maxed = rank >= n.maxRank;
                float y = -160f - n.tier * 135f;
                Color fill = maxed ? new Color(br.color.r * 0.35f, br.color.g * 0.35f, br.color.b * 0.35f, 0.97f)
                    : rank > 0 ? new Color(0.13f, 0.12f, 0.15f, 0.97f)
                    : open ? new Color(0.09f, 0.1f, 0.13f, 0.97f) : new Color(0.05f, 0.05f, 0.06f, 0.9f);
                RectTransform box = UIKit.Panel(col, n.name, new Vector2(0.5f, 1f), new Vector2(0f, y - 25f), new Vector2(400f, 96f), fill);
                UIKit.AddOutline(box, can ? UIKit.Gold : rank > 0 ? br.color : open ? UIKit.BorderSteel : UIKit.BorderDim);
                Button btn = box.gameObject.AddComponent<Button>();
                btn.onClick.AddListener(() =>
                {
                    if (tree.Spend(br, node))
                    {
                        SoundFX.Play(SoundFX.LevelUp, game.Stats.transform.position, 0.35f);
                        hoverNode = node; hoverBranch = br;
                    }
                    else { hoverNode = node; hoverBranch = br; }
                    BuildInventory();
                });
                SkillHover hov = box.gameObject.AddComponent<SkillHover>();
                hov.enter = () => { if (hoverNode != node) { hoverNode = node; hoverBranch = br; ShowSkillInfo(root); } };

                UIKit.TextAt(box, n.name, new Vector2(0f, 0.5f), new Vector2(150f, 16f), new Vector2(270f, 36f), 26, TextAnchor.MiddleLeft, open ? Color.white : UIKit.TextMuted);
                string state = maxed ? "MASTERED" : !open ? $"NEEDS {SkillTrees.TierNeeds[n.tier]} IN {br.name}" : can ? "CLICK TO LEARN" : rank > 0 ? "LEARNED" : "";
                UIKit.MetaAt(box, state, new Vector2(0f, 0.5f), new Vector2(150f, -20f), new Vector2(270f, 24f), 13, TextAnchor.MiddleLeft, can ? UIKit.Gold : UIKit.TextMuted);
                // Rank pips on the right.
                for (int r = 0; r < n.maxRank; r++)
                {
                    RectTransform pip = UIKit.Panel(box, "Pip", new Vector2(1f, 0.5f), new Vector2(-30f - (n.maxRank - 1 - r) * 26f, 0f), new Vector2(18f, 18f),
                        r < rank ? br.color : new Color(0.16f, 0.17f, 0.2f));
                    pip.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    pip.GetComponent<Image>().raycastTarget = false;
                }
                UIKit.MetaAt(box, $"{rank}/{n.maxRank}", new Vector2(1f, 0f), new Vector2(-45f, 14f), new Vector2(80f, 20f), 13, TextAnchor.MiddleRight, UIKit.TextMuted);
            }
        }

        ShowSkillInfo(root);
        UIKit.PolyButton(root, "RESET POINTS", "", new Vector2(0.5f, 0f), new Vector2(560f, 60f), new Vector2(320f, 56f), false, tree.Spent > 0, () => { tree.ResetAll(); BuildInventory(); }, 22);
    }

    // The line at the bottom: what the node under the mouse does.
    Text skillInfo;
    void ShowSkillInfo(RectTransform root)
    {
        if (skillInfo) Destroy(skillInfo.transform.parent.gameObject);
        RectTransform panel = UIKit.Panel(root, "Skill Info", new Vector2(0.5f, 0f), new Vector2(-180f, 75f), new Vector2(1180f, 90f), new Color(0.04f, 0.045f, 0.065f, 0.95f));
        panel.GetComponent<Image>().raycastTarget = false;
        string text = hoverNode == null ? "Point at a skill to read what it does. Click to learn it when you have a point to spend."
            : $"<b>{hoverNode.name.ToUpper()}</b>   ·   {hoverBranch?.name}, tier {hoverNode.tier + 1}\n{hoverNode.description}";
        skillInfo = UIKit.Label(panel, text, 22, TextAnchor.MiddleLeft, UIKit.Bone);
        skillInfo.supportRichText = true;
        skillInfo.rectTransform.offsetMin = new Vector2(28f, 6f);
        skillInfo.rectTransform.offsetMax = new Vector2(-20f, -6f);
    }
}

public class SkillHover : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler
{
    public System.Action enter;
    public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) => enter?.Invoke();
}

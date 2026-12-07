using System.Linq;
using TheArtifacts.Core.Account;
using TheArtifacts.Core.Combat;
using TheArtifacts.PC.Game;
using UnityEngine;

namespace TheArtifacts.Mobile
{
    /// <summary>The artifacts page: what the account owns, the worn ones first. To be read here; they are put on in the PC game.</summary>
    public sealed partial class CheckInApp
    {
        const float RowHeight = 92f;
        /// <summary>How far a list is scrolled, in points.</summary>
        float _scroll;

        void ArtifactsTab(Rect page)
        {
            var profile = GameSession.Profile;
            var owned = profile.Artifacts
                .Select(o => (def: PrototypeContent.Artifact(o.Id), o.Count))
                .Where(a => a.def != null)
                .OrderByDescending(a => profile.Equipped.Contains(a.def.Id))
                .ThenByDescending(a => a.def.IsGeneral ? 0 : (int)a.def.Rarity)
                .ThenBy(a => a.def.Name)
                .ToList();
            GUI.Label(new Rect(page.x, page.y, page.width, 36f), "Artifacts", GameUi.With(GameUi.Title, size: 24));
            GUI.Label(new Rect(page.x, page.y + 36f, page.width, 20f), $"{owned.Count} owned  ·  {profile.Equipped.Count} worn", _state);
            var view = new Rect(page.x, page.y + 68f, page.width, page.height - 68f);
            if (owned.Count == 0)
            {
                GUI.Label(new Rect(view.x, view.y + 40f, view.width, 80f), "Nothing yet. Beat a Guardian in the PC game and what it drops is listed here.",
                    GameUi.With(_centre, color: GameUi.Dim));
                return;
            }
            Scroll(view, owned.Count * RowHeight);
            GUI.BeginGroup(view);
            for (var i = 0; i < owned.Count; i++)
            {
                var r = new Rect(0f, i * RowHeight - _scroll, view.width, RowHeight - 8f);
                if (r.yMax < 0f || r.y > view.height) continue;
                var (a, count) = owned[i];
                var worn = profile.Equipped.Contains(a.Id);
                var color = GradeColor(a);
                GameUi.Panel(r, 0.95f, worn ? GameUi.Gold : (Color?)null);
                var slot = new Rect(r.x + 10f, r.y + 10f, 64f, 64f);
                GameUi.Slot(slot, color);
                var icon = GameUi.Icon(a.Id);
                if (icon != null) GUI.DrawTexture(new Rect(slot.x + 4f, slot.y + 4f, 56f, 56f), icon, ScaleMode.ScaleToFit);
                GUI.Label(new Rect(r.x + 86f, r.y + 8f, r.width - 96f, 24f), count > 1 ? $"{a.Name}  ×{count}" : a.Name, GameUi.With(_name, size: 16, color: color));
                var kind = (a.IsGeneral ? "General" : a.Rarity.ToString()) + "  ·  " + Progress.SlotName(a.Slot) + (worn ? "  ·  worn" : "");
                GUI.Label(new Rect(r.x + 86f, r.y + 31f, r.width - 96f, 18f), kind, GameUi.With(_state, size: 12, color: worn ? GameUi.Gold : GameUi.Dim));
                GUI.Label(new Rect(r.x + 86f, r.y + 49f, r.width - 96f, 32f), a.Description, _fine);
            }
            GUI.EndGroup();
        }

        /// <summary>A drag (or the wheel) inside a list moves it, within its length.</summary>
        void Scroll(Rect view, float length)
        {
            var e = Event.current;
            if (e.type == EventType.MouseDrag && view.Contains(e.mousePosition)) _scroll -= e.delta.y;
            else if (e.type == EventType.ScrollWheel && view.Contains(e.mousePosition)) _scroll += e.delta.y * 12f;
            _scroll = Mathf.Clamp(_scroll, 0f, Mathf.Max(0f, length - view.height));
        }

        static Color GradeColor(ArtifactDef a) => a.IsGeneral ? new Color(0.9f, 0.9f, 0.9f) : a.Rarity switch
        {
            Rarity.Relic => new Color(0.65f, 0.65f, 0.6f),
            Rarity.Heirloom => new Color(0.3f, 0.6f, 1f),
            Rarity.Treasure => new Color(0.7f, 0.4f, 1f),
            _ => new Color(1f, 0.65f, 0.2f),
        };
    }
}

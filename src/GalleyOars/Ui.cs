using System;
using System.Collections.ObjectModel;
using HarmonyLib;
using SeaPower;
using SeapowerUI;
using SeapowerUI.ViewModels;

namespace GalleyOars
{
    /// <summary>Right-click menu entries for player galleys (installed at the first mission).</summary>
    internal static class Ui
    {
        static bool _installed;

        public static void InstallOnce(Harmony h)
        {
            if (_installed || h == null) return;
            _installed = true;
            try
            {
                var m1 = AccessTools.Method(typeof(ObjectBaseViewModel), "GetContextMenuItems");
                if (m1 != null) h.Patch(m1, postfix: new HarmonyMethod(typeof(Ui), nameof(OwnMenuPost)));
                var m2 = AccessTools.Method(typeof(MapUnitViewModel), "GetContextMenuItems");
                if (m2 != null) h.Patch(m2, postfix: new HarmonyMethod(typeof(Ui), nameof(MapMenuPost)));
                Plugin.L.LogWarning("Galleys: menu entries installed");
            }
            catch (Exception e) { Plugin.L.LogError("Galleys menus: " + e.Message); }
        }

        static ContextMenuItem Item(string label, Action act)
        {
            return new ContextMenuItem(label, (TrulyObservableCollection<ContextMenuItem>)null, (System.Windows.Input.ICommand)new DelegateCommand((object _) =>
            {
                try { act?.Invoke(); } catch (Exception e) { Plugin.L.LogError("Galleys menu: " + e.Message); }
            }), null, null, null, null, null, null, null);
        }

        static void OwnMenuPost(ObjectBaseViewModel __instance, ref TrulyObservableCollection<ContextMenuItem> __result)
        {
            try { Add(__instance?._objectBase, __result); } catch (Exception e) { Plugin.L.LogError("Galleys menu: " + e.Message); }
        }

        static void MapMenuPost(MapUnitViewModel __instance, ref TrulyObservableCollection<ContextMenuItem> __result)
        {
            try { Add(__instance?.Unit?.BaseObject, __result); } catch (Exception e) { Plugin.L.LogError("Galleys menu: " + e.Message); }
        }

        static void Add(ObjectBase o, TrulyObservableCollection<ContextMenuItem> menu)
        {
            if (menu == null || o == null || o._taskforce != Globals._playerTaskforce) return;
            if (!Runner.Galleys.TryGetValue(o, out var g)) return;
            var m = (Collection<ContextMenuItem>)(object)menu;
            if (g.OarCount > 0 && Plugin.Stamina.Value)
            {
                string mood = g.Stamina > 70f ? "fresh" : g.Stamina > 30f ? "working" : g.Stamina > 10f ? "tiring" : "exhausted";
                m.Add(Item($"Rowers ({Galley.SkillText(g.Skill)}) {g.Stamina:0}% ({mood}), top speed {g.RowingCapKn():0.0} kn", () => { }));
            }
            if (g.Linked)
            {   // the sails themselves are in Ship > Sail (Sailing)
                if (g.CanMakeSail) m.Add(Item(g.MastUp ? "Make sail (sails set, oars in)" : "Step the masts and make sail (about 2 minutes)", g.MakeSail));
                if (g.CanClear) m.Add(Item("Clear for battle (oars out, sails in, masts down)", g.ClearForBattle));
                return;
            }
            if (g.CanRaise) m.Add(Item("Raise mast", g.Raise));
            if (g.CanSet) { g.SailSpeedKn(); m.Add(Item($"Set sail (wind gives ~{g.SailSpeedShown:0.0} kn on this course)", g.SetSail)); }
            if (g.CanLower) m.Add(Item("Lower mast (clear for battle)", g.Lower));
            if (g.CanFurl) m.Add(Item("Furl sail (take to the oars)", g.Furl));
        }

        internal static void Alert(ObjectBase o, string text)
        {
            try { if (o != null && o._taskforce == Globals._playerTaskforce) Globals._mainGameViewModel?.RaiseAlert(o, text); } catch { }
        }
    }
}

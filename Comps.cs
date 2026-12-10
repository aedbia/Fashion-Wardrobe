using ABEasyLib;
using RimWorld;
using System;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace Fashion_Wardrobe
{
    public class FashionOverrideComp : ThingComp,IABaseComp
    {
        private Pawn Pawn => (parent as Pawn);

        internal bool FashionClothesEnable;
        internal bool OnWorkNoDraft = false;
        internal ThingOwner<Apparel> Clothes;
        internal Dictionary<string, FWCompData> DrawRule = [];
        private bool draft;
        private bool underRoof;
        internal bool Draft
        {
            get { return draft; }
            set
            {
                if (draft != value)
                {
                    draft = value;
                    draftValueChange = true;
                }
            }
        }

        public bool draftValueChange = false;

        internal bool UnderRoof
        {
            get { return underRoof; }
            set
            {
                if (underRoof != value)
                {
                    underRoof = value;
                    UnderRoofChange = true;
                }
            }
        }

        public List<Apparel> DrawApparels => GetApparel();

        public bool UnderRoofChange = false;
        public bool listion = false;

        public FashionOverrideComp()
        {
            FashionClothesEnable = FWSetting.DefaultEnableFashion;
            Clothes = new ThingOwner<Apparel>(new FWApparelHolder(this));
        }

        public override void PostExposeData()
        {
            Scribe_Values.Look(ref FashionClothesEnable, "FashionClothesEnable", true);
            Scribe_Values.Look(ref OnWorkNoDraft, "OnWorkNoDraft", false);
            Scribe_Deep.Look(ref Clothes, "clothes",
            [
                new FWApparelHolder(this)
            ]);
            Clothes ??= new ThingOwner<Apparel>(new FWApparelHolder(this));
            if (Clothes.InnerListForReading.Count > 1)
            {
                List<Apparel> apparels = Clothes.InnerListForReading;
                SortCloths(ref apparels);
            }

            Scribe_Collections.Look(ref DrawRule, "DrawRule", LookMode.Value, LookMode.Deep);
            if (DrawRule == null)
            {
                DrawRule = [];
            }
            else if (DrawRule.Count > 0)
            {
                List<string> list = [.. DrawRule.Keys];
                for (int x = 0; x < list.Count; x++)
                {
                    string a = list[x];
                    if (DrawRule[a] == null)
                    {
                        DrawRule[a] = new FWCompData();
                    }
                }
            }
        }

        public override void CompTick()
        {
            base.CompTick();
            Draft = Pawn.Drafted;
            if (!FWSetting.OnlyForColonist || Pawn.IsColonist)
            {
                if (Pawn.Map != null)
                {
                    UnderRoof = !Pawn.Position.UsesOutdoorTemperature(Pawn.Map);
                }
                if (draftValueChange || UnderRoofChange)
                {
                    if (!FWMod.HATWeakerLoaded&& Pawn.apparel != null)
                    {
                        Pawn.apparel.Notify_ApparelChanged();
                    }
                    draftValueChange = false;
                    UnderRoofChange = false;
                }
            }
        }

        public void AddApparel(Apparel apparel, bool removeHolder = false)
        {
            if (Clothes == null)
            {
                return;
            }
            if (apparel != null && !Clothes.Contains(apparel))
            {
                if (!FWSetting.CanAddConflict)
                {
                    Clothes.RemoveAll(a => !ApparelUtility.CanWearTogether(a.def, apparel.def, Pawn.RaceProps.body));
                }
                if (removeHolder)
                {
                    Apparel apparel1 = FWUtility.NewApparel(apparel.def);
                    apparel1.SetColor(apparel.DrawColor);
                    apparel1.StyleDef = apparel.StyleDef;
                    Clothes.TryAdd(apparel1, 1);
                }
                else
                {
                    Clothes.TryAdd(apparel, 1);
                }
                AddDefaultDrawRule(apparel.def.defName);
            }

        }
        public void AddDefaultDrawRule(string defName)
        {
            DrawRule ??= [];
            if ((DrawRule.Count == 0 || !DrawRule.ContainsKey(defName))
                && !FWSetting.DefaultCompDatas.NullOrEmpty() && FWSetting.DefaultCompDatas.TryGetValue(defName, out FWCompData data))
            {
                DrawRule.Add(defName, data);
            }
        }
        public List<Apparel> GetApparel()
        {
            if (Pawn == null)
            {
                return [];
            }
            List<Apparel> list0;
            if (FashionClothesEnable && Clothes.Count != 0 && (!Pawn.Drafted || !OnWorkNoDraft))
            {
                list0 = [.. Clothes];
            }
            else
            {
                list0 = [];
            }
            bool flag = !list0.NullOrEmpty();
            List<Apparel> list1 = [];
            List<Apparel> wornApparel = Pawn.apparel.WornApparel;
            if (!FWSetting.OnlyShowFashion && !wornApparel.NullOrEmpty())
            {
                for (int i = 0; i < wornApparel.Count; i++)
                {
                    Apparel apparel = wornApparel[i];
                    if (list0.All(b => ApparelUtility.CanWearTogether(apparel.def, b.def, Pawn.RaceProps?.body ?? BodyDefOf.Human)))
                    {
                        list1.Add(apparel);
                    }
                    AddDefaultDrawRule(apparel.def.defName);
                }
            }
            if (flag)
            {
                list1.AddRange(list0);
            }
            if (list1.Count > 0)
            {
                RemoveNoDisplayGraphic(ref list1);
                SortCloths(ref list1);
            }
            return list1;
        }

        public static void SortCloths(ref List<Apparel> apparels)
        {
            if (apparels.NullOrEmpty())
            {
                return;
            }
            apparels.Sort((a, b) => GetPriority(a, b));
        }
        private static int GetPriority(Apparel a, Apparel b)
        {
            int ai = a.def.apparel.LastLayer.drawOrder;
            int bi = b.def.apparel.LastLayer.drawOrder;
            var aTag = a.def.apparel.tags;
            if (!aTag.NullOrEmpty() && aTag.Contains("ABVisiblePants"))
            {
                ai -= 1;
            }
            var bTag = b.def.apparel.tags;
            if (!bTag.NullOrEmpty() && bTag.Contains("ABVisiblePants"))
            {
                bi -= 1;
            }
            return ai.CompareTo(bi);
        }

        public void RemoveNoDisplayGraphic(ref List<Apparel> apparels)
        {
            var map = Pawn.MapHeld;
            var pos = Pawn.Position;
            bool posInMap = map != null && pos.InBounds(map);
            bool inVacuum = posInMap && map.Biome.inVacuum && pos.GetVacuum(map) < 0.5f;
            bool InDoor = posInMap && !Pawn.Position.UsesOutdoorTemperature(map);
            apparels.RemoveAll(a =>
            {
                if (!DrawRule.NullOrEmpty() && DrawRule.TryGetValue(a.def.defName, out FWCompData data))
                {
                    {
                        if (data.Hide)
                        {
                            return true;
                        }
                        if (!Pawn.Drafted)
                        {
                            if (data.HideNoFight)
                            {
                                return true;
                            }
                        }
                        else if (FWSetting.ShowInDoorFight)
                        {
                            return false;
                        }
                        if (posInMap)
                        {
                            if (ModsConfig.OdysseyActive && data.HideNonVacuum)
                            {
                                return inVacuum;
                            }
                            else
                            if (data.HideInDoor && InDoor)
                            {
                                return true;
                            }
                        }
                    }
                }
                return false;
            });
        }

        internal void ApplyPreset(FWPresetData preset)
        {
            if (preset.apparels.NullOrEmpty())
            {
                return;
            }
            foreach (string defName in preset.apparels.Keys)
            {
                var def = ThingDef.Named(defName);
                if (def == null)
                {
                    continue;
                }
                Apparel apparel = FWUtility.NewApparel(def);
                if (apparel != null)
                {
                    if (preset.apparels.TryGetValue(defName, out FWPresetApparelData aData))
                    {
                        if (apparel.GetComp<CompColorable>() != null)
                        {
                            apparel.SetColor(aData.color);
                        }
                        if (!aData.styleDef.NullOrEmpty())
                        {
                            ThingStyleDef styleDef = DefDatabase<ThingStyleDef>.GetNamedSilentFail(aData.styleDef);
                            if (styleDef != null)
                            {
                                apparel.SetStyleDef(styleDef);
                            }
                        }
                        else
                        {
                            if (aData.pathIndex != -1)
                            {
                                apparel.SetApparelIDNumberWithPathIndex(aData.pathIndex);
                            }
                        }
                    }
                    AddApparel(apparel, false);
                }
            }
        }
        public class FWApparelHolder(FashionOverrideComp comp) : IThingHolder
        {
            public FashionOverrideComp comp = comp;
            public IThingHolder ParentHolder => comp.ParentHolder;

            public void GetChildHolders(List<IThingHolder> outChildren)
            {
                ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());
            }

            public ThingOwner GetDirectlyHeldThings()
            {
                return comp.Clothes ?? new ThingOwner<Apparel>();
            }
        }
    }
    public class FWCompData : IExposable
    {
        public bool Hide = false;
        public bool HideInDoor = false;
        public bool HideNoFight = false;
        public bool HideNonVacuum = false;

        public void ExposeData()
        {
            Scribe_Values.Look(ref Hide, "HideValue", false);
            Scribe_Values.Look(ref HideInDoor, "HideInDoor", false);
            Scribe_Values.Look(ref HideNoFight, "HideNoFight", false);
            Scribe_Values.Look(ref HideNoFight, "HideNonVacuum", false);
        }
    }

}

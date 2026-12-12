using UnityEngine;

/// <summary>
/// The body a creature is given for everything a body decides - what a blow meets, which part it
/// lands on, the three bands of the creature's own swing, and whether a jump clears it - where the
/// one its prefab carries does not fit the model that is drawn.
/// </summary>
/// <remarks>
/// A choice, the user's of 10 December 2026, made after measuring every model against its capsule
/// and against the original's height (COMOBJ.DAT, 3/32 m a unit) and trying the boxes in play:
/// here the body follows the model, so that a blow lands where it is seen to land. Where the model
/// is much smaller than the original's creature (lizardmen 1.76 m against 2.16, trolls 2.15 against
/// 2.63, golems 2.17 against 3.00) the model would have to grow for the body to be the original's,
/// and the maintainer agreed on 10 December 2026 to grow them: those models (and the ghouls')
/// are drawn bigger by the original's height over the model's (<see cref="Body.modelScale"/>), and
/// their bodies grow with them. The fire elemental, half the original's height, followed at the
/// maintainer's request of 12 December 2026. The heights are the capsules the creatures had,
/// changed by the user's percentages; the giant rats and the lurkers take the original's 9 units.
///
/// The lines between the parts are shares of the body's height for the player's aimed blow
/// (Utils.AimedBodyPart()): legs below, head above, torso or arms between. A dwarf has short legs
/// and a big head, a lizardman a long neck, the headless only a stump where a head would be, and a
/// spider no legs or head to aim at apart from its body.
/// </remarks>
public static class CreatureBodies
{
    /// <summary>One kind of creature's body: its height, where its bottom sits above the creature's
    /// origin, its radius (0 keeps the prefab's), the two lines between its parts, and how much bigger
    /// its model is drawn than the prefab's (1: as it is).</summary>
    public readonly struct Body
    {
        public readonly float height;
        public readonly float bottom;
        public readonly float radius;
        public readonly float legsBelow;
        public readonly float headAbove;
        public readonly float modelScale;

        public Body(float height, float bottom = 0.0f, float radius = 0.0f,
                    float legsBelow = Utils.AimLegsBelow, float headAbove = Utils.AimHeadAbove, float modelScale = 1.0f)
        {
            this.height = height;
            this.bottom = bottom;
            this.radius = radius;
            this.legsBelow = legsBelow;
            this.headAbove = headAbove;
            this.modelScale = modelScale;
        }

        /// <summary>The same body for its model drawn <paramref name="k"/> times bigger: height, bottom
        /// and radius (<paramref name="prefabRadius"/> if it kept the prefab's) times k, the lines as they were.</summary>
        public Body Grown(float k, float prefabRadius)
        {
            return new Body(height * k, bottom * k, (radius > 0.0f ? radius : prefabRadius) * k, legsBelow, headAbove, k);
        }

        /// <summary>The same body <paramref name="factor"/> times as tall, from the same bottom, its lines and
        /// model as they were: for a creature that crouches when it fights, where almost every blow lands.</summary>
        public Body HeightTimes(float factor)
        {
            return new Body(height * factor, bottom, radius, legsBelow, headAbove, modelScale);
        }
    }

    // How much bigger a model is drawn: the original's height (COMOBJ.DAT, 3/32 m a unit) over the
    // height the model was measured at standing (the parade of 10 December 2026); the headless the
    // user's own 1.19, which puts its shoulders where a man's would be.
    private const float LizardmanGrowth = 23 * UUObject.yScale / 1.76f;
    private const float TrollGrowth = 28 * UUObject.yScale / 2.15f;
    private const float GolemGrowth = 32 * UUObject.yScale / 2.17f;
    private const float GhoulGrowth = 20 * UUObject.yScale / 1.78f;
    private const float HeadlessGrowth = 1.19f;

    // The fire elemental's model grown by 90% of the original's 26 units over the 1.2 m capsule its prefab
    // was given (the flames are particles, which the parade could not measure): the user's choice of 12
    // December 2026, a tenth smaller than the first growth, which he liked but which stuck in a doorway.
    // The cause was Kweepa's stretch (FireElemental.ModelStretch), then on the root, which made the
    // body 0.75 m wide; the model keeps it, so it is drawn half again as tall as the growth alone.
    private const float FireElementalGrowth = 0.90f * 26 * UUObject.yScale / 1.20f;

    /// <summary>
    /// The fire elemental's radius, not grown with it: 0.45 m, what its 0.3 m capsule was in truth under
    /// the root's stretch before mod 2250, which passed doorways.
    /// </summary>
    private const float FireElementalRadius = 0.45f;

    /// <summary>The radius of every grown model's prefab.</summary>
    private const float PrefabRadius = 0.4f;

    /// <summary>
    /// The least height whose high swing reaches the player's head, as the original's goblins, ghouls
    /// and fighters do: the swing's middle, two thirds of the body plus half its 20 units
    /// (Critter.GetSwingBase(), Utils.GetSwingMiddle()), above the player's 23 units
    /// (PlayerObject.GetBody()) from 1.828 m.
    /// </summary>
    private const float ReachesTheHead = 1.83f;

    /// <summary>
    /// A body of <paramref name="height"/> whose head box is cut to <paramref name="headScale"/> of
    /// itself from the top, legs and torso staying where they were: the body ends lower, and its lines
    /// become shares of the shorter height.
    /// </summary>
    private static Body HeadShrunk(float height, float headScale,
                                   float legsBelow = Utils.AimLegsBelow, float headAbove = Utils.AimHeadAbove)
    {
        float shorter = height * (1.0f - (1.0f - headScale) * (1.0f - headAbove));
        return new Body(shorter, legsBelow: legsBelow * height / shorter, headAbove: headAbove * height / shorter);
    }

    /// <summary>A line off the body: a spider's whole body is torso and arms to the aim.</summary>
    private const float NoLine = float.PositiveInfinity;

    /// <summary>The body of a creature of type <paramref name="type"/>, if it has one of its own here.</summary>
    public static bool TryGet(EObjectType type, out Body body)
    {
        switch (type)
        {
        // worms and slugs: 0.5 m, where they had 1.0 m; a slug's radius narrowed to fit
        case EObjectType.Rotworm:
        case EObjectType.Bloodworm:
            body = new Body(0.5f);
            return true;
        case EObjectType.FleshSlug:
        case EObjectType.AcidSlug:
            body = new Body(0.5f, radius: 0.25f);
            return true;

        // giant rats: the original's 9 units
        case EObjectType.GiantRatBrown:
        case EObjectType.GiantRatGrey:
            body = new Body(9 * UUObject.yScale);
            return true;

        // spiders: 0.58 m of radius, wider than the prefab's 0.40, closer to the legs the model spreads,
        // and as low as a capsule that wide can be (never narrower than tall): 1.16 m. 0.655 m, which a
        // doorway (half a tile, 1.5 m) should have let through with its 10% skin, stuck in one in play,
        // and was too tall. No legs or head to aim at.
        case EObjectType.GiantSpider:
        case EObjectType.WolfSpider:
        case EObjectType.DreadSpider:
            body = new Body(2.0f * 0.58f, radius: 0.58f, legsBelow: -NoLine, headAbove: NoLine);
            return true;

        // goblins: 1.74 m, the model's height, less 4% after the first try in play
        case EObjectType.GoblinA:
        case EObjectType.GoblinB:
        case EObjectType.GoblinC:
        case EObjectType.GoblinD:
        case EObjectType.GoblinE:
        case EObjectType.GoblinF:
            body = new Body(1.74f * 0.96f);
            return true;

        // skeleton: 1.70 m + 8%, the head from 81%; then 8% lower for the posture it fights in (the hostile
        // parade of 10 December 2026: a creature is struck almost only while it fights)
        case EObjectType.Skeleton:
            body = new Body(1.70f * 1.08f, headAbove: Utils.AimHeadAbove - 0.04f).HeightTimes(0.92f);
            return true;

        // mountainmen: 1.60 m - 8%, short legs (45%) and a big head (from 77%, then 82%), its box cut by a
        // fifth from the top after the second try in play
        case EObjectType.MountainmanA:
        case EObjectType.MountainmanB:
            body = HeadShrunk(1.60f * 0.92f, 0.80f, legsBelow: 0.45f, headAbove: 0.82f);
            return true;

        // lizardmen: 1.80 m - 5%, a long neck, its head box cut by a tenth from the top, grown with the
        // model; then, for the posture they fight in, 5% lower and the head from 84%
        case EObjectType.GreenLizardman:
        case EObjectType.RedLizardman:
        case EObjectType.GreyLizardman:
            body = HeadShrunk(1.80f * 0.95f, 0.90f, headAbove: 0.84f).Grown(LizardmanGrowth, PrefabRadius).HeightTimes(0.95f);
            return true;

        // lurkers: the original's 9 units, from where their capsule began; the radius narrowed to fit
        case EObjectType.Lurker:
        case EObjectType.DeepLurker:
            body = new Body(9 * UUObject.yScale, bottom: 0.08f, radius: 4.5f * UUObject.yScale);
            return true;

        // the male fighters and the outcast, one model: 1.86 m + 10%, then - 5% after the first try in play,
        // and - 4% for the posture they fight in
        case EObjectType.Outcast:
        case EObjectType.FighterC:
        case EObjectType.FighterD:
        case EObjectType.FighterE:
            body = new Body(1.86f * 1.10f * 0.95f * 0.96f);
            return true;

        // the female fighter: 1.90 m - 8% for the posture she fights in, then the least that reaches the
        // player's head with her high swing, as the original's does (the user, 10 December 2026)
        case EObjectType.FighterA:
        case EObjectType.FighterB:
            body = new Body(ReachesTheHead);
            return true;

        // ghouls: 1.80 m - 5%, grown with the model, then made the least that reaches the player's head
        // with the high swing, as the original's does (the user, 10 December 2026)
        case EObjectType.GhoulA:
        case EObjectType.GhoulB:
        case EObjectType.DarkGhoul:
            body = new Body(1.80f * 0.95f).Grown(GhoulGrowth, PrefabRadius).HeightTimes(ReachesTheHead / (1.80f * 0.95f * GhoulGrowth));
            return true;

        // the headless: its 1.70 m body with the head box halved, so it ends 0.1275 m above the
        // shoulders, at the stump
        case EObjectType.Headless:
            body = HeadShrunk(1.70f, 0.50f).Grown(HeadlessGrowth, PrefabRadius);
            return true;

        // trolls, one model: 2.20 m - 5%, grown with it. The great troll to the original's height; the
        // troll a tenth smaller than the great one and the feral troll halfway, so the three can be told
        // apart (the user, 10 December 2026; the original gives all three 28 units)
        case EObjectType.GreatTroll:
            body = new Body(2.20f * 0.95f).Grown(TrollGrowth, PrefabRadius);
            return true;
        case EObjectType.FeralTroll:
            body = new Body(2.20f * 0.95f).Grown(TrollGrowth * 0.95f, PrefabRadius);
            return true;
        case EObjectType.Troll:
            body = new Body(2.20f * 0.95f).Grown(TrollGrowth * 0.90f, PrefabRadius);
            return true;

        // ghosts float: their 2.20 m less 25%, taken off the bottom, so the top stays where it was; the
        // lines 4 points lower for the posture they fight in
        case EObjectType.GhostA:
        case EObjectType.GhostB:
        case EObjectType.GhostC:
        case EObjectType.DireGhost:
            body = new Body(2.20f * 0.75f, bottom: -0.5f + 2.20f * 0.25f,
                            legsBelow: Utils.AimLegsBelow - 0.04f, headAbove: Utils.AimHeadAbove - 0.04f);
            return true;

        // gazer: 1.50 m as it was, moved down by a fifth of it, onto the model
        case EObjectType.Gazer:
            body = new Body(1.50f, bottom: -1.50f * 0.20f);
            return true;

        // mages, the sorceress and Tyball: - 5%
        case EObjectType.MageA:
        case EObjectType.MageB:
        case EObjectType.MageD:
        case EObjectType.MageE:
        case EObjectType.MageF:
        case EObjectType.Tyball:
            body = new Body(2.00f * 0.95f);
            return true;
        case EObjectType.Sorceress:
            body = new Body(1.95f * 0.95f);
            return true;

        // golems, one model: 2.00 m + 5%, grown with it, each a little below the original's height so its
        // head goes less through a door's frame (the opening is 2.44 m), and the weaker ones smaller: the
        // earth golem 15% under it, the stone golem 10%, the metal golem 5% (the user, 10 December 2026)
        case EObjectType.EarthGolem:
            body = new Body(2.00f * 1.05f).Grown(GolemGrowth * 0.85f, PrefabRadius);
            return true;
        case EObjectType.StoneGolem:
            body = new Body(2.00f * 1.05f).Grown(GolemGrowth * 0.90f, PrefabRadius);
            return true;
        case EObjectType.MetalGolem:
            body = new Body(2.00f * 1.05f).Grown(GolemGrowth * 0.95f, PrefabRadius);
            return true;

        // the Slasher of Veils: its 2.90 m, the head from 80%
        case EObjectType.SlasherOfVeils:
            body = new Body(2.90f, headAbove: Utils.AimHeadAbove - 0.05f);
            return true;

        // the reaper: 2.00 m + 5% (its branches over its head drop as it fights, so its body leaves them out)
        case EObjectType.Reaper:
            body = new Body(2.00f * 1.05f);
            return true;

        // fire elemental: its model grown at the maintainer's request (12 December 2026; it had been made
        // 1.18 m, the least a plain jump does not clear), its body the original's 26 units, 2.44 m, its
        // radius held to what passes a doorway
        case EObjectType.FireElemental:
            body = new Body(26 * UUObject.yScale, radius: FireElementalRadius, modelScale: FireElementalGrowth);
            return true;
        }

        body = default;
        return false;
    }
}

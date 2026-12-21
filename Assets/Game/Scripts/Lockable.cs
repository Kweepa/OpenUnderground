using UnityEngine;

public abstract class Lockable : UUObject
{
    public AudioClip unlockClip;
    public AudioClip tryClip;

    /// <summary>
    /// Whether this door or chest is locked, and its lock: the first lock (type 271) on its list, which may hold
    /// other things too, as UW.EXE 0x3831b (checkLock, USEITEMS.C) looks for it with Obj_InList. Without one there
    /// is no lock, whatever else the list holds: a portcullis of level 1 links a door trap, whose flags read as
    /// locked when the first object was taken for the lock, and every pick used on it broke (fix 531).
    /// </summary>
    public bool Locked(out UUObject lockObj)
    {
        lockObj = FindLock();
        return lockObj != null && (lockObj.flags & (1u << 0)) != 0;
    }

    private UUObject FindLock()
    {
        UUObject obj = link > 0 ? LevelLoader.GetObj(link) : null;
        for (int guard = 0; obj != null && guard < 1024; ++guard)
        {
            if (obj.type == EObjectType.Lock)
            {
                return obj;
            }
            obj = obj.chainIndex != 0 ? LevelLoader.GetObj(obj.chainIndex) : null;
        }

        return null;
    }

    public void Unlock()
    {
        if (Locked(out UUObject lockObj))
        {
            lockObj.flags &= ~(1 << 0);
            Utils.PlayClip(unlockClip, transform.position);

            // The original's unlock sends event 6 down the door's own list (UW.EXE 0x38481), which
            // only an unlock trigger answers, and the game has none: the trigger that follows a
            // lock is an open trigger, for the opening (Door.Open()). Nothing goes down the lock's
            // own link either, which holds the key's id plus 512, not an object: it used to reach
            // whatever object had that index, a secret door or a create object trap among them.
        }
    }

    /// <summary>
    /// Unlocks with a key, a pick or the Open spell, and then takes the lock away unless it is one
    /// that survives being opened. The original frees the lock when bit 10 of its first word is
    /// clear and only clears the locked bit otherwise (UW.EXE 0x3831b, at 0x384a2); bit 10 is flags
    /// bit 1 here. Three of the game's 84 locks have it clear, one on a door and the two on chests,
    /// so that door cannot be locked again once it has been opened.
    /// </summary>
    private void UnlockAndUseUp()
    {
        if (!Locked(out UUObject lockObj))
        {
            return;
        }

        Unlock();

        // Taken out of the list wherever it is in it, as the original's Obj_Rem does.
        if ((lockObj.flags & (1 << 1)) == 0)
        {
            Unchain(lockObj);
        }
    }

    private void Unchain(UUObject target)
    {
        if (link == target.objectIndex)
        {
            link = target.chainIndex;
        }
        else
        {
            UUObject prev = link > 0 ? LevelLoader.GetObj(link) : null;
            for (int guard = 0; prev != null && guard < 1024; ++guard)
            {
                if (prev.chainIndex == target.objectIndex)
                {
                    prev.chainIndex = target.chainIndex;
                    break;
                }
                prev = prev.chainIndex != 0 ? LevelLoader.GetObj(prev.chainIndex) : null;
            }
        }

        target.chainIndex = 0;
    }

    /// <summary>
    /// Whether a skill may try this lock at all. The original's lock routine refuses a lock at
    /// difficulty 15 before any roll, so only its key opens it, and one at 14 to any skill below
    /// 31 (UW.EXE 0x3831b, at 0x38412). Picklock stops at 30, so a lock at 14 opens without its
    /// key only to the Open spell, whose skill is 45. The difficulty is the lock's z.
    /// </summary>
    private static bool SkillMayTryLock(int skill, UUObject lockObj)
    {
        return lockObj.z != 15 && (lockObj.z != 14 || skill >= 31);
    }

    /// <summary>
    /// The Open spell on this door or chest: the original rolls the spell's skill against three
    /// times the lock's difficulty, like a pick (UW.EXE 0x3831b, called from 0x3599f).
    /// </summary>
    /// <returns>True when the lock opened.</returns>
    public bool TryUnlockWithSpell(int skill)
    {
        if (!Locked(out UUObject lockObj) || !SkillMayTryLock(skill, lockObj))
        {
            return false;
        }

        if (Skills.GetResult(skill, 3 * lockObj.z) < Skills.ESkillTestResult.Success)
        {
            return false;
        }

        UnlockAndUseUp();
        return true;
    }

    public override void TryInteract(UUObject originator, UUObject sender, EAction action)
    {
        bool isLocked = Locked(out UUObject lockObj);
        if (isLocked)
        {
            bool unlocked = false;
            Key key = originator as Key;
            if (key != null)
            {
                if (key.type == EObjectType.Lockpick)
                {
                    TryUseLockpick(key, lockObj);
                }
                else if (TryUnlock(key, GetKeyholePos()))
                {
                    clipToPlay = unlockClip;
                }
                else
                {
                    clipToPlay = tryClip;
                    Messages.Add(1, 2);
                }
            }
            else
            {
                if (PlayerInput.UseKeyAutomatically)
                {
                    foreach (UUObject invItem in Inventory.GetAllCarriedItems())
                    {
                        if (TryUnlock(invItem, GetKeyholePos()))
                        {
                            clipToPlay = unlockClip;
                            unlocked = true;
                            break;
                        }
                    }
                }
                if (!unlocked)
                {
                    if (Cheats.sCheats.giveAllKeys)
                    {
                        clipToPlay = unlockClip;
                        Unlock();
                        Messages.Add("You finagle the lock open.");
                    }
                    else
                    {
                        clipToPlay = tryClip;
                        Messages.Add($"The {singularName} is locked.");
                    }
                }
            }
        }
        else
        {
            if (originator is Key key)
            {
                if (key.type == EObjectType.Lockpick)
                {
                    if (lockObj != null)
                    {
                        Messages.Add(1, 122); // that is not locked (UW.EXE 0x36ade)
                    }
                    else
                    {
                        Messages.Add(1, 3); // there is no lock on that
                    }
                    return;
                }

                if (TryLock(key, GetKeyholePos()))
                {
                    return;
                }

                if (lockObj != null && key.getClass == EClass.Keys)
                {
                    if (!KeyMatchesLock(key, lockObj))
                    {
                        clipToPlay = tryClip;
                        Messages.Add(1, 2);
                    }
                    else
                    {
                        Messages.Add(1, 6); // that is already open
                    }
                }
                else
                {
                    Messages.Add(1, 3); // there is no lock on that
                }
            }
            else
            {
                LockableOpen();
            }
        }
    }

    public abstract void LockableOpen();
    protected abstract Vector3 GetKeyholePos();

    private static bool CanLockWithKey(Door door)
    {
        return door != null && !door.isOpen;
    }

    public static bool KeyMatchesLock(UUObject key, UUObject lockObj)
    {
        if (key == null || lockObj == null || key.getClass != EClass.Keys)
        {
            return false;
        }

        int lockId = lockObj.special & 63;
        if (lockId == 0)
        {
            return false;
        }

        int keyId = key.ownerIndex & 63;
        return keyId == lockId;
    }

    /// <summary>Inventory Y hint: Pick / Unlock / Lock when aiming at a lockable (attempt allowed even if key does not fit or there is no lock).</summary>
    public bool TryGetKeyUseHint(UUObject key, out string hint)
    {
        hint = null;
        if (key == null || key.getClass != EClass.Keys)
        {
            return false;
        }

        if (key.type == EObjectType.Lockpick)
        {
            hint = "Pick";
            return true;
        }

        if (Locked(out _))
        {
            hint = "Unlock";
            return true;
        }

        if (this is Door door && CanLockWithKey(door))
        {
            hint = "Lock";
            return true;
        }

        return false;
    }

    protected bool TryLock(UUObject key, Vector3 keyholePos)
    {
        if (this is not Door door || !CanLockWithKey(door))
        {
            return false;
        }

        if (Locked(out _))
        {
            return false;
        }

        Locked(out UUObject lockObj);
        if (!KeyMatchesLock(key, lockObj))
        {
            return false;
        }

        lockObj.flags |= 1 << 0;
        Utils.PlayClip(unlockClip, transform.position);
        Messages.Add(1, 4); // the key locks the lock
        unlocker = key;
        unlockTime = 0.0f;
        this.keyholePos = keyholePos;
        return true;
    }

    protected bool TryUnlock(UUObject key, Vector3 _keyholePos)
    {
        bool unlocked = false;

        if (key.getClass == EClass.Keys)
        {
            if (Locked(out UUObject lockObj) && KeyMatchesLock(key, lockObj))
            {
                UnlockAndUseUp();
                unlocked = true;
                Messages.Add(1, 5); // the key unlocks the lock
                unlocker = key;
                unlockTime = 0.0f;
                keyholePos = _keyholePos;
            }
        }

        return unlocked;
    }

    protected AudioClip clipToPlay;

    protected UUObject unlocker;
    protected float unlockTime;
    private Vector3 keyholePos;

    protected void TryUseLockpick(Key lockpick, UUObject lockObj)
    {
        // try to pick lock. borrowed logic from Hank once again :)
        // The original's lock routine refuses the two key-only difficulties before rolling
        // (UW.EXE 0x3831b), so those never open to a pick. The roll is still made there, so a pick
        // can break on them as on any other lock; the original's pick never breaks. The original
        // rolls plain Picklock (0x36a78); the +1 here is kept, since a new character rarely has more
        // than 10. The gate reads the skill without it: at 30 + 1 a pick would reach Open's 31.
        int skill = Skills.GetSkill(ESkill.Picklock);
        Skills.ESkillTestResult result = Skills.GetResult(1 + skill, 3 * lockObj.z);
        if (!SkillMayTryLock(skill, lockObj) && result > Skills.ESkillTestResult.Failure)
        {
            result = Skills.ESkillTestResult.Failure;
        }

        switch (result)
        {
        case Skills.ESkillTestResult.CriticalFailure:
            // Against 15, not 20: with the key-only locks rolling too, 20 broke about 40% of the
            // picks tried on locks of difficulty 13 and up; 15 brings that to about 30% (the
            // user's number, 2 October 2026).
            if (Skills.GetResult(PlayerData.sData.dexterity, 15) < Skills.ESkillTestResult.Success)
            {
                Messages.Add("The pick broke.");
                Utils.PlayClip(lockpick.lockpickBreak, transform.position);
                if (lockpick.quantity > 1)
                {
                    --lockpick.quantity;
                }
                else
                {
                    Utils.DestroyItem(lockpick);
                }
            }
            else
            {
                Messages.Add(1, 120);
                Utils.PlayClip(lockpick.lockpickFail, transform.position);
            }
            break;
        case Skills.ESkillTestResult.Failure:
            Messages.Add(1, 120);
            Utils.PlayClip(lockpick.lockpickFail, transform.position);
            break;
        case Skills.ESkillTestResult.Success:
        case Skills.ESkillTestResult.CriticalSuccess:
            UnlockAndUseUp();
            Messages.Add(1, 121);
            break;
        }
    }
    
    public override void Update()
    {
        base.Update();

        if (Time.deltaTime > 0.0f)
        {
            if (clipToPlay != null)
            {
                Utils.PlayClip(clipToPlay, transform.position, 2.0f);
                clipToPlay = null;
            }
            
            if (unlocker)
            {
                unlockTime += Time.deltaTime;
                if (unlockTime > 2.0f)
                {
                    unlocker = null;
                }
            }
        }
    }

    

    public void OnGUI()
    {
        GUI.depth = (int)EGUIDepth.KeyFloater;

        if (unlocker != null)
        {
            Camera guiCam = PlayerObject.Player != null ? PlayerObject.Player.mainCamera : null;
            if (guiCam == null)
            {
                return;
            }

            DataLoader dl = DataLoader.sDataLoader;
            Texture2D tex = null;
            if (dl != null && dl.objTex != null)
            {
                int ti = (int)unlocker.type;
                if (ti >= 0 && ti < dl.objTex.Length)
                {
                    tex = dl.objTex[ti];
                }
            }

            if (tex == null)
            {
                return;
            }

            Vector3 screenPoint =
                guiCam.WorldToScreenPoint(keyholePos + 0.05f * unlockTime * Vector3.up);
            if (screenPoint.z > 0.0f)
            {
                float w = UiScale.S(64);
                float h = UiScale.S(64 * 1.2f);
                UiScale.DrawTexture(new Rect(screenPoint.x - w / 2, guiCam.pixelHeight - screenPoint.y - h / 2, w, h), tex);
            }
        }
    }
}

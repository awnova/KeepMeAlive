//====================[ Imports ]====================
using EFT.InventoryLogic;
using Fika.Core.Networking;
using Fika.Core.Networking.LiteNetLib.Utils;

namespace KeepMeAlive.Networking.Fika.Packets
{
    //====================[ Core State Packets ]====================
    public struct BleedingOutPacket : INetSerializable
    {
        public string playerId;
        public float timeRemaining;
        public int livesRemaining;
        // How the body went down (RMPlayer.DownFallKind...): the fall to play, the world pelvis and root yaw it starts
        // from, and where the pelvis lies from the root. Fika sends none of it, and each observer sees the player
        // later than the others do.
        public int fallKind;
        public float pelvisX, pelvisY, pelvisZ;
        public float yaw;
        public float offsetX, offsetZ;

        public void Deserialize(NetDataReader reader)
        {
            playerId = reader.GetString();
            timeRemaining = reader.GetFloat();
            livesRemaining = reader.GetInt();
            fallKind = reader.GetInt();
            pelvisX = reader.GetFloat();
            pelvisY = reader.GetFloat();
            pelvisZ = reader.GetFloat();
            yaw = reader.GetFloat();
            offsetX = reader.GetFloat();
            offsetZ = reader.GetFloat();
        }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(playerId ?? string.Empty);
            writer.Put(timeRemaining);
            writer.Put(livesRemaining);
            writer.Put(fallKind);
            writer.Put(pelvisX);
            writer.Put(pelvisY);
            writer.Put(pelvisZ);
            writer.Put(yaw);
            writer.Put(offsetX);
            writer.Put(offsetZ);
        }
    }

    public struct RevivedPacket : INetSerializable
    {
        public string playerId;
        public string reviverId;
        public int source; // ReviveSource cast to int (0=Self, 1=Team, 2=Defib)

        public void Deserialize(NetDataReader reader)
        {
            playerId = reader.GetString();
            reviverId = reader.GetString();
            source = reader.GetInt();
        }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(playerId ?? "");
            writer.Put(reviverId ?? "");
            writer.Put(source);
        }
    }

    public struct PlayerStateResetPacket : INetSerializable
    {
        public string playerId;
        public bool isDead;
        public float cooldownSeconds;

        public void Deserialize(NetDataReader reader)
        {
            playerId = reader.GetString();
            isDead = reader.GetBool();
            cooldownSeconds = reader.GetFloat();
        }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(playerId ?? "");
            writer.Put(isDead);
            writer.Put(cooldownSeconds);
        }
    }

    // Periodic state heartbeat broadcast by players in a non-None state. Sent every ~5s and on transitions for late-joiners.
    public struct PlayerStateResyncPacket : INetSerializable
    {
        public string playerId;
        public int    state;                 // RMState cast to int
        public float  criticalTimer;
        public float  invulTimer;
        public float  cooldownTimer;
        public string reviverId;
        public int    reviveRequestedSource; // ReviveSource cast to int (0=Self, 1=Team, 2=Defib)
        public int    livesRemaining;
        public string draggerId;             // Owner's current dragger (empty when released)
        public bool   limp;                  // Whether the player is still limp
        public bool   hasLyingOffset;        // Whether the owner knows where the pelvis lies from the root
        public float  lyingOffsetX, lyingOffsetZ;
        public bool   hasDropRest;           // Where the body was put down after a drag (a late joiner missed the release)
        public float  dropX, dropZ, dropSpineYaw;
        public bool   dropOnBack;
        public bool   selfReviving;

        public void Deserialize(NetDataReader reader)
        {
            playerId              = reader.GetString();
            state                 = reader.GetInt();
            criticalTimer         = reader.GetFloat();
            invulTimer            = reader.GetFloat();
            cooldownTimer         = reader.GetFloat();
            reviverId             = reader.GetString();
            reviveRequestedSource = reader.GetInt();
            livesRemaining        = reader.GetInt();
            draggerId             = reader.GetString();
            limp                  = reader.GetBool();
            hasLyingOffset        = reader.GetBool();
            lyingOffsetX          = reader.GetFloat();
            lyingOffsetZ          = reader.GetFloat();
            hasDropRest           = reader.GetBool();
            dropX                 = reader.GetFloat();
            dropZ                 = reader.GetFloat();
            dropSpineYaw          = reader.GetFloat();
            dropOnBack            = reader.GetBool();
            selfReviving          = reader.GetBool();
        }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(playerId ?? "");
            writer.Put(state);
            writer.Put(criticalTimer);
            writer.Put(invulTimer);
            writer.Put(cooldownTimer);
            writer.Put(reviverId ?? "");
            writer.Put(reviveRequestedSource);
            writer.Put(livesRemaining);
            writer.Put(draggerId ?? "");
            writer.Put(limp);
            writer.Put(hasLyingOffset);
            writer.Put(lyingOffsetX);
            writer.Put(lyingOffsetZ);
            writer.Put(hasDropRest);
            writer.Put(dropX);
            writer.Put(dropZ);
            writer.Put(dropSpineYaw);
            writer.Put(dropOnBack);
            writer.Put(selfReviving);
        }
    }

    // Owner -> everyone: the owner took their body back from the limp state (moved, or a revive started), with the
    // yaw of their body (root) at that moment. Fika replicates position and look, never body yaw, and an observer's
    // root stops turning while its body is ragdolled; observers roll the body onto this yaw, and onto the root they
    // see the player at (their own replicated copy, which every observer sees with its own delay).
    public struct GetUpPacket : INetSerializable
    {
        public string playerId;
        public float  yaw;

        public void Deserialize(NetDataReader reader)
        {
            playerId = reader.GetString();
            yaw      = reader.GetFloat();
        }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(playerId ?? "");
            writer.Put(yaw);
        }
    }

    // Owner -> everyone: the owner's self-revive key went down (they stab themselves with a stim pen for holdSeconds), with the yaw of
    // their body (root) at that moment, which a body lying prone rolls onto its back along (SelfStimSequence).
    public struct SelfStimPacket : INetSerializable
    {
        public string playerId;
        public float  holdSeconds;
        public float  yaw;

        public void Deserialize(NetDataReader reader)
        {
            playerId    = reader.GetString();
            holdSeconds = reader.GetFloat();
            yaw         = reader.GetFloat();
        }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(playerId ?? "");
            writer.Put(holdSeconds);
            writer.Put(yaw);
        }
    }

    // Owner -> everyone: the key was let go before the hold was over.
    public struct SelfStimCancelPacket : INetSerializable
    {
        public string playerId;

        public void Deserialize(NetDataReader reader)
        {
            playerId = reader.GetString();
        }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(playerId ?? "");
        }
    }

    //====================[ Revival Action Packets ]====================
    public struct SelfReviveStartPacket : INetSerializable
    {
        public string playerId;

        public void Deserialize(NetDataReader reader)
        {
            playerId = reader.GetString();
        }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(playerId ?? "");
        }
    }

    public struct TeamHelpPacket : INetSerializable
    {
        public string reviveeId;
        public string reviverId;

        public void Deserialize(NetDataReader reader)
        {
            reviveeId = reader.GetString();
            reviverId = reader.GetString();
        }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(reviveeId ?? "");
            writer.Put(reviverId ?? "");
        }
    }

    public struct TeamCancelPacket : INetSerializable
    {
        public string reviveeId;
        public string reviverId;

        public void Deserialize(NetDataReader reader)
        {
            reviveeId = reader.GetString();
            reviverId = reader.GetString();
        }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(reviveeId ?? "");
            writer.Put(reviverId ?? "");
        }
    }

    public struct TeamReviveStartPacket : INetSerializable
    {
        public string reviveeId;
        public string reviverId;
        public int source; // ReviveSource cast to int (1=Team, 2=Defib)

        public void Deserialize(NetDataReader reader)
        {
            reviveeId = reader.GetString();
            reviverId = reader.GetString();
            source = reader.GetInt();
        }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(reviveeId ?? "");
            writer.Put(reviverId ?? "");
            writer.Put(source);
        }
    }

    //====================[ Team Healing Packets ]====================
    public struct TeamHealPacket : INetSerializable
    {
        public string patientId;
        public string healerId;
        public string itemId;

        public void Deserialize(NetDataReader reader)
        {
            patientId = reader.GetString();
            healerId = reader.GetString();
            itemId = reader.GetString();
        }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(patientId ?? "");
            writer.Put(healerId ?? "");
            writer.Put(itemId ?? "");
        }
    }

    // Patient -> healer: the requested item's use started (and how long it takes, s), or why it won't.
    public struct TeamHealResultPacket : INetSerializable
    {
        public string patientId;
        public string healerId;
        public string itemId;
        public bool success;
        public string reason;
        public float useSeconds;

        public void Deserialize(NetDataReader reader)
        {
            patientId = reader.GetString();
            healerId = reader.GetString();
            itemId = reader.GetString();
            success = reader.GetBool();
            reason = reader.GetString();
            useSeconds = reader.GetFloat();
        }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(patientId ?? "");
            writer.Put(healerId ?? "");
            writer.Put(itemId ?? "");
            writer.Put(success);
            writer.Put(reason ?? "");
            writer.Put(useSeconds);
        }
    }

    // Patient -> healer: the use that started is over, run to the end or stopped early.
    public struct TeamHealUseEndedPacket : INetSerializable
    {
        public string patientId;
        public string healerId;
        public string itemId;
        public bool completed;

        public void Deserialize(NetDataReader reader)
        {
            patientId = reader.GetString();
            healerId = reader.GetString();
            itemId = reader.GetString();
            completed = reader.GetBool();
        }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(patientId ?? "");
            writer.Put(healerId ?? "");
            writer.Put(itemId ?? "");
            writer.Put(completed);
        }
    }

    // Owner -> everyone: a defib lost a use but stayed in the inventory. The counter is not an inventory operation, so
    // Fika never carries it; without this the other peers (and anyone looting the body) keep the old count.
    public struct DefibUsesPacket : INetSerializable
    {
        public string ownerId;
        public string itemId;
        public float usesLeft;

        public void Deserialize(NetDataReader reader)
        {
            ownerId = reader.GetString();
            itemId = reader.GetString();
            usesLeft = reader.GetFloat();
        }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(ownerId ?? "");
            writer.Put(itemId ?? "");
            writer.Put(usesLeft);
        }
    }

    //====================[ Drag Packets ]====================
    // Shares drag start and release events with all peers. A release of a lifted body names who will say where it comes
    // to rest (declarerId: whoever let go; empty when nobody will): every peer waits for that word (DropRestPacket).
    public struct DragStatePacket : INetSerializable
    {
        public string reviveeId;
        public string draggerId;
        public bool active;
        public string declarerId;

        public void Deserialize(NetDataReader reader)
        {
            reviveeId = reader.GetString();
            draggerId = reader.GetString();
            active = reader.GetBool();
            declarerId = reader.GetString();
        }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(reviveeId ?? "");
            writer.Put(draggerId ?? "");
            writer.Put(active);
            writer.Put(declarerId ?? "");
        }
    }

    // Declarer -> everyone, once the body it let go of has settled on the declarer's own screen: where it lies, the pelvis
    // (level), the spine's yaw (pelvis to shoulders) and whether it lies on its back or its front. Every peer's body eases onto it and the owner's real body goes
    // under it. From the same sender as the release, so it always comes after it.
    public struct DropRestPacket : INetSerializable
    {
        public string reviveeId;
        public string declarerId;
        public float x, z;
        public float spineYaw;
        public bool onBack;

        public void Deserialize(NetDataReader reader)
        {
            reviveeId = reader.GetString();
            declarerId = reader.GetString();
            x = reader.GetFloat();
            z = reader.GetFloat();
            spineYaw = reader.GetFloat();
            onBack = reader.GetBool();
        }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(reviveeId ?? "");
            writer.Put(declarerId ?? "");
            writer.Put(x);
            writer.Put(z);
            writer.Put(spineYaw);
            writer.Put(onBack);
        }
    }

    // Dragger -> everyone, several times a second while dragging: the yaw of the dragger's body. Fika sends a player's
    // look, never their body's yaw, so every other peer's hold frame (DragSession) would face only roughly where the
    // dragger's does. Sent unreliable sequenced: only the latest matters.
    public struct DragHeadingPacket : INetSerializable
    {
        public string draggerId;
        public float yaw;

        public void Deserialize(NetDataReader reader)
        {
            draggerId = reader.GetString();
            yaw = reader.GetFloat();
        }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(draggerId ?? "");
            writer.Put(yaw);
        }
    }

    //====================[ Redeploy ]====================
    // The owner redeployed: left a corpse with the gear where the body lay, and came back at a spawn point. Every other
    // peer builds the same corpse from the equipment (same item ids as the owner's, so looting it lines up), posed as its
    // own copy of the body lies; the bones here are only the fallback for a peer whose copy cannot supply them.
    public struct RedeployPacket : INetSerializable
    {
        public string playerId;
        public int livesRemaining;
        public float spawnX, spawnY, spawnZ;
        public float yaw;
        // The owner's belt rule (the server's LoseBeltOnRedeploy): true when a belt in the ArmBand slot stayed on the player,
        // so every peer drops exactly what the owner moved.
        public bool keepBelt;
        // False when no corpse was made (the player kept their gear).
        public bool hasCorpse;
        public Item equipment;
        // Seven floats per bone: position, then rotation (x y z w).
        public float[] bones;

        public void Deserialize(NetDataReader reader)
        {
            playerId = reader.GetString();
            livesRemaining = reader.GetInt();
            spawnX = reader.GetFloat();
            spawnY = reader.GetFloat();
            spawnZ = reader.GetFloat();
            yaw = reader.GetFloat();
            keepBelt = reader.GetBool();
            hasCorpse = reader.GetBool();
            if (!hasCorpse) return;

            equipment = reader.GetItem();
            int count = reader.GetInt();
            bones = new float[count];
            for (int i = 0; i < count; i++) bones[i] = reader.GetFloat();
        }

        public void Serialize(NetDataWriter writer)
        {
            writer.Put(playerId ?? "");
            writer.Put(livesRemaining);
            writer.Put(spawnX);
            writer.Put(spawnY);
            writer.Put(spawnZ);
            writer.Put(yaw);
            writer.Put(keepBelt);
            bool corpse = hasCorpse && equipment != null && bones != null;
            writer.Put(corpse);
            if (!corpse) return;

            writer.PutItem(equipment);
            writer.Put(bones.Length);
            for (int i = 0; i < bones.Length; i++) writer.Put(bones[i]);
        }
    }
}

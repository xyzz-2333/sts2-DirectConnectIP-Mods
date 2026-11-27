using System.IO;

namespace DirectConnectIP.Network.Packets;

public enum QuickSlSignal : byte
{
    RestartRun,
    AbandonRun
}

public class QuickSlSignalPacket : IModPacket
{
    public ModPacketType Type => ModPacketType.QuickSlSignal;
    public QuickSlSignal Signal { get; private set; }

    public QuickSlSignalPacket() { }
    public QuickSlSignalPacket(QuickSlSignal signal) { Signal = signal; }

    public void Serialize(BinaryWriter writer) => writer.Write((byte)Signal);
    public void Deserialize(BinaryReader reader) => Signal = (QuickSlSignal)reader.ReadByte();
}

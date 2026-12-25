using System;
using System.Collections.Generic;

namespace _3SharpView
{
    // Decodes the 3Input binary stream (see 3input source/protocol.h).
    // Version 4 is 32 bytes (no gyro), version 5 appends three gyro values.
    public class PacketReader
    {
        private readonly List<byte> buffer = new List<byte>();

        public IEnumerable<inputs> Feed(byte[] data, int count)
        {
            for (int i = 0; i < count; i++) buffer.Add(data[i]);
            var result = new List<inputs>();
            int pos = 0;
            while (buffer.Count - pos >= 3)
            {
                int version = buffer[pos + 2];
                int size = version == 4 ? 32 : version == 5 ? 38 : 0;
                if (buffer[pos] != 'I' || buffer[pos + 1] != '3' || size == 0)
                {
                    pos++; // out of sync, look for the next header
                    continue;
                }
                if (buffer.Count - pos < size) break;
                result.Add(Decode(buffer.GetRange(pos, size).ToArray()));
                pos += size;
            }
            buffer.RemoveRange(0, pos);
            return result;
        }

        private static inputs Decode(byte[] p)
        {
            var input = new inputs
            {
                seq = p[3],
                btn = BitConverter.ToUInt32(p, 4),
                cp_x = BitConverter.ToInt16(p, 8),
                cp_y = BitConverter.ToInt16(p, 10),
                tp_x = BitConverter.ToInt16(p, 12),
                tp_y = BitConverter.ToInt16(p, 14),
                cpp_x = BitConverter.ToInt16(p, 16),
                cpp_y = BitConverter.ToInt16(p, 18),
                hasGyro = p.Length >= 38,
            };
            if (input.hasGyro)
            {
                input.gyro_x = BitConverter.ToInt16(p, 32);
                input.gyro_y = BitConverter.ToInt16(p, 34);
                input.gyro_z = BitConverter.ToInt16(p, 36);
            }
            return input;
        }
    }
}

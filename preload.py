"""Ask Unity 4.5.3 to decode short Vorbis effects at load time."""
from pathlib import Path
from struct import unpack_from
import sys


def effects(data):
    # This Windows player uses little-endian objects, 32-bit path IDs
    # and no type trees. The file header itself is big-endian.
    _, size, version, base = unpack_from(">4I", data)
    if (size != len(data) or version != 9 or data[16:20] != bytes(4)
            or data[20:28] != b"4.5.3f3\0"
            or unpack_from("<3I", data, 28) != (5, 0, 0)):
        raise ValueError("Expected the GOG 4.5.3f3 asset format")
    count, = unpack_from("<I", data, 40)
    if not 44 + count * 20 <= base <= size:
        raise ValueError("Invalid object table")
    for i in range(count):
        _, offset, length, kind, cls, _ = unpack_from("<IIIiHH", data, 44 + i * 20)
        if kind != 83 or cls != 83:  # AudioClip
            continue
        start = base + offset
        end = start + length
        if length < 24 or end > size:
            raise ValueError("Invalid AudioClip size")
        name_size, = unpack_from("<I", data, start)
        fields = start + 4 + ((name_size + 3) & ~3)
        if fields + 20 > end:
            raise ValueError("Invalid AudioClip header")
        _, codec, _, mode, payload = unpack_from("<5I", data, fields)
        if codec != 14 or mode != 1:
            continue  # Leave PCM and the streamed music alone.
        if (data[fields + 20:fields + 24] != b"OggS"
                or fields + 20 + ((payload + 3) & ~3) != end):
            raise ValueError("Expected an inline Vorbis clip")
        yield fields + 12  # m_Stream, 1 = compressed in memory, 0 = decode on load


def preload(folder):
    if not (folder / "Managed" / "FrameVR.dll").is_file():
        raise ValueError("Expected a staged VR copy")
    total = 0
    for name in ("resources", "sharedassets0", "sharedassets1", "sharedassets7"):
        path = folder / (name + ".assets")
        data = path.read_bytes()
        offsets = list(effects(data))
        with path.open("r+b") as stream:
            for offset in offsets:
                stream.seek(offset)
                stream.write(b"\0")
        total += len(offsets)
    print(f"Set {total} effects to decode on load")


if __name__ == "__main__":
    preload(Path(sys.argv[1]))

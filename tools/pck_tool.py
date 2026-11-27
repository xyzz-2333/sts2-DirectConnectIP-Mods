"""Update the manifest and source localization in an existing Godot PCK v3."""
import hashlib
import io
from pathlib import Path
import struct
import sys


def read_pack(path):
    stream = Path(path).open('rb')
    header = stream.read(104)
    assert header[:8] == b'GDPC\x03\0\0\0', 'Expected Godot PCK v3'
    flags, base, directory = struct.unpack_from('<IQQ', header, 20)
    assert flags == 2, f'Unsupported flags: {flags}'
    stream.seek(directory)
    count, = struct.unpack('<I', stream.read(4))
    entries = []
    for _ in range(count):
        length, = struct.unpack('<I', stream.read(4))
        name = stream.read(length).rstrip(b'\0').decode()
        offset, size = struct.unpack('<QQ', stream.read(16))
        digest = stream.read(16)
        entry_flags, = struct.unpack('<I', stream.read(4))
        entries.append((name, base + offset, size, digest, entry_flags))
    return stream, header, entries


def update_manifest(source, manifest, destination):
    stream, header, entries = read_pack(source)
    out = io.BytesIO()
    out.write(header + bytes(128 - len(header)))
    table = []
    for name, offset, size, digest, flags in entries:
        stream.seek(offset)
        data = stream.read(size)
        assert hashlib.md5(data).digest() == digest, f'MD5 mismatch: {name}'
        if name == 'mod_manifest.json':
            data = Path(manifest).read_bytes()
        elif name.startswith('DirectConnectIP/localization/'):
            resource = Path(manifest).parent / name
            if resource.is_file():
                data = resource.read_bytes()
        position = out.tell()
        table.append((name, position - 128, len(data), hashlib.md5(data).digest(), flags))
        out.write(data)
        out.write(bytes(-out.tell() % 32))
    directory = out.tell()
    out.write(struct.pack('<I', len(table)))
    for name, offset, size, digest, flags in table:
        encoded = name.encode()
        encoded += bytes(-len(encoded) % 4)
        out.write(struct.pack('<I', len(encoded)) + encoded)
        out.write(struct.pack('<QQ', offset, size) + digest + struct.pack('<I', flags))
    out.seek(24)
    out.write(struct.pack('<QQ', 128, directory))
    Path(destination).write_bytes(out.getvalue())
    stream.close()
    verify, _, written = read_pack(destination)
    for name, offset, size, digest, flags in written:
        verify.seek(offset)
        assert hashlib.md5(verify.read(size)).digest() == digest, name
    print(f'PASS: {destination}; {len(written)} files, all MD5 checks match')


if __name__ == '__main__':
    if sys.argv[1] == 'update':
        update_manifest(*sys.argv[2:])
    elif sys.argv[1] == 'extract':
        stream, _, entries = read_pack(sys.argv[2])
        output = Path(sys.argv[3])
        output.mkdir(parents=True, exist_ok=True)
        for name, offset, size, digest, flags in entries:
            if any(term in name for term in sys.argv[4:]):
                stream.seek(offset)
                data = stream.read(size)
                assert hashlib.md5(data).digest() == digest, name
                print(name)
                (output / name.replace('/', '_')).write_bytes(data)

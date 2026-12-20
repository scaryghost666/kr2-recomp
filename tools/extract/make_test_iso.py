# Builds synthetic Xbox 360-style XDVDFS images to test KR2Extract against known contents.
import os, sys, struct, random, hashlib, json

SECTOR = 2048

def build(tree, path, partition=0x2080000, bad_name=None, truncate=False):
    """tree: dict name -> bytes (file) or dict (folder). Returns {relpath: sha1} for files, set of dirs."""
    out = bytearray()  # partition-relative content, sectors
    # reserve sectors 0..33 (header at 32)
    next_sector = [34]
    blobs = {}  # sector -> bytes
    expect_files, expect_dirs = {}, set()

    def alloc(nbytes):
        s = next_sector[0]
        next_sector[0] += max(1, (nbytes + SECTOR - 1) // SECTOR)
        return s

    def write_dir(d, rel):
        names = sorted(d.keys(), key=lambda n: n.upper())
        # children first so we know their sectors
        info = {}
        for n in names:
            v = d[n]
            r = (rel + '/' + n) if rel else n
            if isinstance(v, dict):
                sec, size = write_dir(v, r)
                info[n] = (sec, size, 0x10)
                expect_dirs.add(r)
            else:
                sec = alloc(len(v)) if len(v) else 0
                if len(v): blobs[sec] = v
                info[n] = (sec, len(v), 0x80)
                expect_files[r] = hashlib.sha1(v).hexdigest()
        if not names:
            return 0, 0
        # balanced BST in preorder; entries 4-byte aligned, never crossing a sector boundary
        order = []
        def bst(lo, hi):
            if lo > hi: return None
            mid = (lo + hi) // 2
            node = {'name': names[mid]}
            order.append(node)
            node['l'] = bst(lo, mid - 1); node['r'] = bst(mid + 1, hi)
            return node
        bst(0, len(names) - 1)
        pos = 0
        for node in order:
            ln = 14 + len(node['name']); ln = (ln + 3) & ~3
            if (pos % SECTOR) + ln > SECTOR: pos += SECTOR - (pos % SECTOR)
            node['pos'] = pos; pos += ln
        table = bytearray(b'\xff' * (((pos + SECTOR - 1) // SECTOR) * SECTOR))
        for node in order:
            n = node['name']; sec, size, attr = info[n]
            l = node['l']['pos'] // 4 if node['l'] else 0
            r = node['r']['pos'] // 4 if node['r'] else 0
            nb = (bad_name if (bad_name and n == 'REPLACE_ME') else n).encode('ascii')
            e = struct.pack('<HHIIBB', l, r, sec, size, attr, len(nb)) + nb
            e += b'\xff' * (((len(e) + 3) & ~3) - len(e))
            table[node['pos']:node['pos'] + len(e)] = e
        sec = alloc(len(table)); blobs[sec] = bytes(table)
        return sec, len(table)

    root_sec, root_size = write_dir(tree, '')
    hdr = bytearray(SECTOR)
    hdr[0:20] = b'MICROSOFT*XBOX*MEDIA'
    struct.pack_into('<II', hdr, 20, root_sec, root_size)
    hdr[0x7EC:0x7EC + 20] = b'MICROSOFT*XBOX*MEDIA'
    blobs[32] = bytes(hdr)

    with open(path, 'wb') as f:
        f.write(os.urandom(4096))  # junk where the video partition would be
        for sec, data in blobs.items():
            f.seek(partition + sec * SECTOR); f.write(data)
        end = partition + next_sector[0] * SECTOR
        f.truncate(end - 2 * SECTOR if truncate else end)
    return expect_files, sorted(expect_dirs)

if __name__ == '__main__':
    random.seed(1)
    rb = lambda n: bytes(random.getrandbits(8) for _ in range(n))
    many = {('file%03d.bin' % i): rb(random.randint(0, 3000)) for i in range(120)}  # table spans several sectors
    tree = {
        'default.xex': rb(70000),
        'media': {'sub': {'deep': {'a.txt': b'hello'}}, 'exact.bin': rb(3 * SECTOR), 'Zed.DAT': rb(10)},
        'empty_dir': {},
        'empty.file': b'',
        'many': many,
        'Mixed_Case_Name.pak': rb(SECTOR + 1),
    }
    d = sys.argv[1]
    os.makedirs(d, exist_ok=True)
    res = {}
    for name, kw in [('xgd3.iso', {}), ('xiso.iso', {'partition': 0}), ('xgd2.iso', {'partition': 0xFD90000}),
                     ('trunc.iso', {'truncate': True})]:
        files, dirs = build(tree, os.path.join(d, name), **kw)
        res[name] = {'files': files, 'dirs': dirs}
    bad = dict(tree); bad['REPLACE_ME'] = b'x'
    build(bad, os.path.join(d, 'evil.iso'), bad_name='..')
    nox = {k: v for k, v in tree.items() if k != 'default.xex'}
    build(nox, os.path.join(d, 'noxex.iso'))
    with open(os.path.join(d, 'not.iso'), 'wb') as f: f.write(os.urandom(1 << 20))
    json.dump(res, open(os.path.join(d, 'expect.json'), 'w'))

"""Offline installer for the frozen VaM 1.8.26 acceleration set (Windows x64)."""
from __future__ import annotations
import argparse
import ctypes
from ctypes import wintypes
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import time
import threading
import zipfile
import zlib

APP = Path(__file__).resolve().parent.parent
SUBDIRS = ('MorphImports', 'ClassificationReceipts', 'PackageTrees', 'BundleDiskCache', 'CompilerBytecode', 'StartupMorphIndex')

def sha(p: Path) -> str | None:
    if not p.is_file(): return None
    with p.open('rb') as f: return hashlib.file_digest(f, 'sha256').hexdigest()

def json_read(p: Path) -> dict:
    return json.loads(p.read_text('utf-8-sig'))

def atomic(p: Path, data: bytes) -> None:
    p.parent.mkdir(parents=True, exist_ok=True)
    fd, name = tempfile.mkstemp(prefix='.vamacc-', dir=p.parent)
    try:
        with os.fdopen(fd, 'wb') as stream:
            stream.write(data); stream.flush(); os.fsync(stream.fileno())
        os.replace(name, p)
    finally:
        if os.path.exists(name): os.unlink(name)

def preserve_version(p: Path, saved: Path, digest: str) -> None:
    game_stopped()
    saved.parent.mkdir(exist_ok=True)
    if not saved.exists():
        fd, name = tempfile.mkstemp(prefix='.preserve-', dir=saved.parent)
        os.close(fd)
        try:
            shutil.copy2(p, name)
            if sha(Path(name)) != digest: raise RuntimeError('Preservation hash mismatch')
            os.replace(name, saved)
        finally:
            if os.path.exists(name): os.unlink(name)
    if sha(saved) != digest or sha(p) != digest: raise RuntimeError('Preservation hash mismatch')

# Toolhelp process enumeration is the documented Windows snapshot API. Keep a
# fresh snapshot for each existing transaction guard; only the API binding is reused.
# Avoid spawning a new tasklist.exe at every file write and every restore row.
class PROCESSENTRY32W(ctypes.Structure):
    _fields_ = [
        ('dwSize', wintypes.DWORD), ('cntUsage', wintypes.DWORD),
        ('th32ProcessID', wintypes.DWORD), ('th32DefaultHeapID', ctypes.c_size_t),
        ('th32ModuleID', wintypes.DWORD), ('cntThreads', wintypes.DWORD),
        ('th32ParentProcessID', wintypes.DWORD), ('pcPriClassBase', wintypes.LONG),
        ('dwFlags', wintypes.DWORD), ('szExeFile', wintypes.WCHAR * 260),
    ]


TH32CS_SNAPPROCESS = 0x00000002
ERROR_NO_MORE_FILES = 18
INVALID_HANDLE_VALUE = ctypes.c_void_p(-1).value
GAME_PROCESS_NAMES = frozenset(('vam.exe', 'vamsteamvr.exe', 'vamopenxr.exe'))
_toolhelp = None


def toolhelp_api():
    global _toolhelp
    if _toolhelp is None:
        # use_last_error retains the thread's Win32 error for ctypes.get_last_error().
        api = ctypes.WinDLL('kernel32.dll', use_last_error=True)
        api.CreateToolhelp32Snapshot.argtypes = [wintypes.DWORD, wintypes.DWORD]
        api.CreateToolhelp32Snapshot.restype = wintypes.HANDLE
        for call in (api.Process32FirstW, api.Process32NextW):
            call.argtypes = [wintypes.HANDLE, ctypes.POINTER(PROCESSENTRY32W)]
            call.restype = wintypes.BOOL
        api.CloseHandle.argtypes = [wintypes.HANDLE]
        api.CloseHandle.restype = wintypes.BOOL
        _toolhelp = api
    return _toolhelp


def process_snapshot_names(api=None) -> set[str]:
    if api is None:
        api = toolhelp_api()
    # A failed snapshot or a partial scan is not evidence that the game is closed.
    handle = api.CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0)
    if handle in (None, 0, INVALID_HANDLE_VALUE):
        raise ctypes.WinError(ctypes.get_last_error())
    try:
        entry = PROCESSENTRY32W()
        entry.dwSize = ctypes.sizeof(entry)
        if not api.Process32FirstW(handle, ctypes.byref(entry)):
            raise ctypes.WinError(ctypes.get_last_error())
        names = set()
        while True:
            names.add(entry.szExeFile.casefold())
            if not api.Process32NextW(handle, ctypes.byref(entry)):
                error = ctypes.get_last_error()
                if error != ERROR_NO_MORE_FILES:
                    raise ctypes.WinError(error)
                break
        return names
    finally:
        if not api.CloseHandle(handle):
            raise ctypes.WinError(ctypes.get_last_error())


def game_stopped() -> None:
    # Global, exact, case-insensitive names: deliberately refuse even if a
    # different installation is running; similarly named helpers aren't matches.
    try:
        running = GAME_PROCESS_NAMES.intersection(process_snapshot_names())
    except Exception as error:
        raise RuntimeError('PROCESS_SNAPSHOT_FAILED: cannot confirm VaM is stopped; no writes allowed') from error
    if running:
        raise RuntimeError('GAME_RUNNING: exit VaM normally before running this tool (' + ', '.join(sorted(running)) + ')')

def cache_root(game: Path) -> Path:
    prefs = json_read(game / 'prefs.json') if (game / 'prefs.json').is_file() else {}
    value = prefs.get('cacheFolder') or 'Cache'
    if not isinstance(value, str): raise ValueError('cacheFolder must be a string')
    p = Path(value)
    return Path(os.path.abspath(p if p.is_absolute() else game / p))

def catalog(root: Path) -> list[Path]:
    result: list[Path] = []
    pending = [(root, ())]
    while pending:
        directory, parents = pending.pop()
        if not directory.exists(): continue
        key = str(directory.resolve()).casefold()
        if key in parents:
            print('SKIP_DIRECTORY_CYCLE', directory); continue
        with os.scandir(directory) as children:
            for child in children:
                if child.is_dir(follow_symlinks=True): pending.append((Path(child.path), (*parents, key)))
                elif child.is_file(follow_symlinks=True) and child.name.casefold().endswith('.var'):
                    result.append(Path(os.path.abspath(child.path)))
    by_name: dict[str, list[Path]] = {}
    for p in result: by_name.setdefault(p.stem.casefold(), []).append(p)
    valid = []
    for paths in by_name.values():
        if len(paths) > 1: print('SKIP_AMBIGUOUS_UID', paths[0].stem, 'count=' + str(len(paths)))
        else:
            p = paths[0]
            if any(c in str(p) for c in '\r\n|'): print('SKIP_PROTOCOL_PATH', p)
            elif not re.fullmatch(r'.+\..+\.\d+', p.stem): print('SKIP_NONSTANDARD_UID', p.name)
            else: valid.append(p)
    return sorted(valid, key=lambda p: str(p).casefold())

class Transaction:
    def __init__(self, game: Path, cache: Path, folder: Path):
        self.game, self.cache, self.folder = game, cache, folder
        self.state_path = folder / 'state.json'
        self.state = dict(status='installing', game=str(game), cache=str(cache), entries=[])
        folder.mkdir(parents=True)
        self.save()

    def save(self) -> None:
        atomic(self.state_path, (json.dumps(self.state, ensure_ascii=False, indent=2) + '\n').encode())

    def allowed(self, p: Path) -> None:
        # Lexical VAR links are replaced, never written through to shared backing libraries.
        p = Path(os.path.abspath(p))
        if not any(p.is_relative_to(root) for root in (self.game, self.cache)):
            raise ValueError('Transaction target escaped game/cache: ' + str(p))

    def put(self, p: Path, source: Path | bytes) -> bool:
        return self.put_pair([(p, source)])

    def put_pair(self, items: list[tuple[Path, Path | bytes]]) -> bool:
        prepared = []
        for p, source in items:
            self.allowed(p)
            digest = sha(source) if isinstance(source, Path) else hashlib.sha256(source).hexdigest()
            before = sha(p)
            if before == digest: continue
            if p.exists() and not p.is_file(): raise ValueError('Not a regular file: ' + str(p))
            prepared.append((p, source, before, digest))
        if not prepared: return False
        game_stopped()
        start = len(self.state['entries'])
        for p, source, before, digest in prepared:
            index = len(self.state['entries'])
            stat = p.stat() if before else None
            link = os.readlink(p) if p.is_symlink() else None
            backup = self.folder / 'backup' / str(index)
            backup.parent.mkdir(exist_ok=True)
            if before and not link:
                backup.parent.mkdir(exist_ok=True); shutil.copy2(p, backup)
                if sha(backup) != before: raise RuntimeError('Backup verification failed')
            entry = dict(path=str(p), before=before, after=digest, link=link,
                         atime=stat.st_atime_ns if stat else None, mtime=stat.st_mtime_ns if stat else None,
                         backup=str(backup.relative_to(self.folder)), status='pending')
            if not link and managed_configuration(p, self.game) is not None:
                installed = self.folder / 'installed-config' / str(index)
                atomic(installed, source.read_bytes() if isinstance(source, Path) else source)
                if sha(installed) != digest: raise RuntimeError('Installed configuration hash mismatch')
                entry['configInstalledBackup'] = str(installed.relative_to(self.folder))
            self.state['entries'].append(entry)
        self.save()  # Durable write-ahead record for the entire pair.
        for offset, (p, source, before, digest) in enumerate(prepared):
            game_stopped()
            if sha(p) != before: raise RuntimeError('Target changed before commit: ' + str(p))
            row = self.state['entries'][start + offset]
            if row['link']:
                # Move the link itself, so restoring does not require symlink-creation privileges.
                os.replace(p, self.folder / row['backup'])
            if isinstance(source, Path):
                fd, name = tempfile.mkstemp(prefix='.vamacc-', dir=p.parent if p.parent.exists() else self._parent(p))
                os.close(fd)
                try:
                    shutil.copyfile(source, name)
                    with open(name, 'rb+') as f: os.fsync(f.fileno())
                    if sha(Path(name)) != digest: raise RuntimeError('Stage hash mismatch')
                    os.replace(name, p)
                finally:
                    if os.path.exists(name): os.unlink(name)
            else: atomic(p, source)
            if sha(p) != digest: raise RuntimeError('Commit hash mismatch')
            self.state['entries'][start + offset]['status'] = 'written'
            self.save()
        return True

    @staticmethod
    def _parent(p: Path) -> Path:
        p.parent.mkdir(parents=True, exist_ok=True)
        return p.parent

    @staticmethod
    def derived_cache(p: Path, cache: Path) -> bool:
        # Only formats this installer generates/converts, in their recorded cache root.
        if not p.is_relative_to(cache): return False
        relative = p.relative_to(cache)
        patterns = {
            'MorphImports': r'imp-[0-9A-Fa-f]{64}\.mri',
            'ClassificationReceipts': r'[0-9A-Fa-f]{64}\.mcr',
            'PackageTrees': r'[0-9A-Fa-f]{64}\.vjt',
        }
        if len(relative.parts) == 3 and relative.parts[0] == 'VaMMemory':
            pattern = patterns.get(relative.parts[1])
            return bool(pattern and re.fullmatch(pattern, p.name))
        if p.parent == cache / 'PackageJSON':
            return bool(re.fullmatch(r'.+\..+\.\d+\.vamcache(?:json|meta)', p.name))
        return ('VaMMemory' not in relative.parts
            and (p.name.endswith('_C.vamcache') or p.name.endswith('_C.vamcachemeta')))

    @classmethod
    def restore(cls, folder: Path, game: Path) -> int:
        state = json_read(folder / 'state.json')
        if Path(state['game']) != game: raise ValueError('Backup belongs to a different game root')
        cache = Path(state['cache'])
        count = 0
        for index in range(len(state['entries']) - 1, -1, -1):
            row = state['entries'][index]
            if row['status'] == 'restored': continue
            p = Path(row['path'])
            if not any(p.is_relative_to(root) for root in (game, cache)): raise ValueError('Invalid backup target')
            current = sha(p)
            backup_rel = Path(row['backup'])
            if backup_rel.is_absolute() or '..' in backup_rel.parts: raise ValueError('Invalid backup file path')
            backup = folder / backup_rel
            if not backup.parent.resolve().is_relative_to(folder.resolve()): raise ValueError('Backup file escaped transaction')
            if row['link'] and backup.is_symlink():
                target = Path(row['link'])
                if not target.is_absolute(): target = p.parent / target
                if sha(target) != row['before']: raise RuntimeError('RESTORE_LINK_SOURCE_CONFLICT: ' + str(p))
                if current not in (None, row['before'], row['after']): raise RuntimeError('RESTORE_CONFLICT: later modification at ' + str(p))
                game_stopped(); os.replace(backup, p)
                if sha(p) != row['before'] or os.readlink(p) != row['link']: raise RuntimeError('Link restore mismatch')
                row['status'] = 'restored'; count += 1
                atomic(folder / 'state.json', (json.dumps(state, ensure_ascii=False, indent=2) + '\n').encode())
                continue
            if current == row['before'] and (not row['link'] or p.is_symlink()):
                row['status'] = 'restored'; continue
            if (current != row['after'] and not row['link'] and not p.is_symlink()
                and (not p.exists() or p.is_file()) and managed_configuration(p, game) is not None):
                restore_configuration(state, folder, row, p, index, current)
                row['status'] = 'restored'; count += 1
                atomic(folder / 'state.json', (json.dumps(state, ensure_ascii=False, indent=2) + '\n').encode())
                continue
            # Independently reproduced all five tester repairs from the published v0.2.6
            # payload and verified this exact final hash. Permit only this known migration,
            # only for the same target and recorded original installed hash.
            known_suite_repair = (p == game / 'BepInEx/plugins/Quest3TriggerUI/Quest3TriggerUI.payload.dll.disabled'
                and row['after'] == 'd80ba26d2b3947bab8a46670100ad21fb18f1e827d75f29eecbcb4d7d2191c68'
                and current == 'ae8f2b4d8577c7657ac2e02389de9aa99c8672b55b61b2822e4197889b0869a4'
                and not row['link'] and not p.is_symlink() and p.is_file())
            if known_suite_repair:
                saved = folder / 'preserved-suite-repair' / (str(index) + '-' + current)
                preserve_version(p,saved,current)
                row['suiteRepairBackup']=str(saved.relative_to(folder))
                row['suiteRepairSHA256']=current
                atomic(folder/'state.json',(json.dumps(state,ensure_ascii=False,indent=2)+'\n').encode())
                print('RESTORE_KNOWN_SUITE_REPAIR_SAVED', p, 'backup='+str(saved),flush=True)
            if current != row['after'] and not known_suite_repair:
                if (row['link'] or p.is_symlink() or (p.exists() and not p.is_file())
                    or not cls.derived_cache(p, cache)):
                    raise RuntimeError('RESTORE_CONFLICT: later modification at ' + str(p))
                # These derived files change during normal use. Save that version
                # before restoring the recorded pre-install bytes, including pairs.
                if current is not None:
                    saved = folder / 'preserved-cache' / (str(index) + '-' + current)
                    preserve_version(p, saved, current)
                    row['cacheConflictBackup'] = str(saved.relative_to(folder))
                    row['cacheConflictSHA256'] = current
                    print('RESTORE_CACHE_SAVED', p, 'backup=' + str(saved))
                else:
                    print('RESTORE_CACHE_MISSING', p)
                row['restoreDisposition'] = 'derived-cache-restore'
                atomic(folder / 'state.json', (json.dumps(state, ensure_ascii=False, indent=2) + '\n').encode())
            game_stopped()
            if row['before'] is None: p.unlink()
            elif row['link']:
                raise RuntimeError('Original symbolic link backup is missing')
            else:
                b = folder / row['backup']
                if sha(b) != row['before']: raise RuntimeError('Backup hash mismatch')
                atomic(p, b.read_bytes())
                os.utime(p, ns=(row['atime'], row['mtime']))
            if sha(p) != row['before']: raise RuntimeError('Restore hash mismatch')
            row['status'] = 'restored'; count += 1
            if count % 128 == 0: print('RESTORE_PROGRESS restored='+str(count)+' remaining='+str(index),flush=True)
            atomic(folder / 'state.json', (json.dumps(state, ensure_ascii=False, indent=2) + '\n').encode())
        state['status'] = 'restored'
        atomic(folder / 'state.json', (json.dumps(state, ensure_ascii=False, indent=2) + '\n').encode())
        return count

def patched(before: bytes, row: dict) -> bytes:
    if hashlib.sha256(before).hexdigest() != row['base']: raise ValueError('Patch base mismatch')
    delta = zlib.decompress((APP / row['patch']).read_bytes())
    if len(delta) != row['length']: raise ValueError('Patch length mismatch')
    result = bytes(v ^ (before[i] if i < len(before) else 0) for i, v in enumerate(delta))
    if hashlib.sha256(result).hexdigest() != row['target']: raise ValueError('Patch result mismatch')
    return result

def configuration(p: Path, updates: dict[tuple[str, str], str]) -> bytes:
    return configured_bytes(p.read_bytes() if p.exists() else b'', updates)

def configured_bytes(data: bytes, updates: dict[tuple[str, str], str]) -> bytes:
    text = data.decode('utf-8-sig')
    lines = text.splitlines(); section = ''; todo = dict(updates); output = []
    seen: set[tuple[str, str]] = set()
    for line in lines:
        match = re.fullmatch(r'\s*\[([^\]]+)\]\s*', line)
        if match: section = match[1]
        elif '=' in line and not line.lstrip().startswith(('#', ';')):
            key = line.split('=', 1)[0].strip(); pair = (section, key)
            if pair in updates:
                if pair in seen: raise ValueError('Duplicate owned configuration key: ' + key)
                line = key + ' = ' + updates[pair]; todo.pop(pair, None); seen.add(pair)
        output.append(line)
    for section in dict.fromkeys(k[0] for k in todo):
        output += ['', '[' + section + ']']
        output += [k[1] + ' = ' + value for k, value in todo.items() if k[0] == section]
    return ('\n'.join(output).strip() + '\n').encode('utf-8')

def managed_configuration(p: Path, game: Path) -> dict[tuple[str, str], str] | None:
    if p == game / 'BepInEx/config/VaM.Memory.cfg':
        return {('TextureLoading', 'Bc7ToolPath'): str(game / 'BepInEx/plugins/Quest3TriggerUI/texconv.exe'),
                ('Diagnostics', 'CriticalPathTiming'): 'false'}
    if p == game / 'doorstop_config.ini':
        return {('UnityDoorstop', 'enabled'): 'true',
                ('UnityDoorstop', 'targetAssembly'): r'BepInEx\core\BepInEx.Preloader.dll'}
    if p == game / 'PerformancePatches/SkinMeshPartDLL.ini': return {}
    return None

def skin_profile(n: int) -> bytes:
    profile = '\n'.join(f'{key}={n}' for key in ('computeColliders', 'skinmeshPart', 'applyMorphs'))
    return ('[threads]\n' + profile + '\nskinmeshPartMaxPerChar=4\napplyMorphMaxPerChar=4\n'
            '[threadsVR]\n' + profile + '\nskinmeshPartMaxPerChar=4\napplyMorphMaxPerChar=4\n[profiler]\nenabled=0\n').encode()

def config_entries(data: bytes) -> tuple[list[str], dict[tuple[str, str], tuple[int, str]]]:
    lines = data.decode('utf-8-sig').splitlines(keepends=True)
    entries: dict[tuple[str, str], tuple[int, str]] = {}
    section = None
    for index, line in enumerate(lines):
        text = line.strip()
        if not text or text.startswith(('#', ';')): continue
        match = re.fullmatch(r'\[([^\]]+)\]', text)
        if match: section = match[1]; continue
        if section is None or '=' not in text: raise ValueError('Unsupported configuration syntax')
        key, value = text.split('=', 1); pair = (section, key.strip())
        if not pair[1] or pair in entries: raise ValueError('Duplicate or empty configuration key')
        entries[pair] = (index, value.strip())
    return lines, entries

def restore_configuration(state: dict, folder: Path, row: dict, p: Path, index: int, current: str | None) -> None:
    if (row.get('restoreDisposition') == 'config-merge' and 'configRestoreSHA256' in row
        and current == row['configRestoreSHA256']):
        print('RESTORE_CONFIG_RESUMED', p); return
    before = b''
    if row['before'] is not None:
        backup = folder / row['backup']
        if sha(backup) != row['before']: raise RuntimeError('Backup hash mismatch')
        before = backup.read_bytes()
    if 'configInstalledBackup' in row:
        installed = (folder / row['configInstalledBackup']).read_bytes()
    else:
        # r2-r4 records contain no installed config bytes. Reconstruct only when
        # the result matches that transaction's exact recorded installation hash.
        updates = managed_configuration(p, Path(state['game']))
        if updates:
            installed = configured_bytes(before, updates)
        else:
            installed = next((data for n in range(1, 9) if hashlib.sha256(data := skin_profile(n)).hexdigest() == row['after']), b'')
    if hashlib.sha256(installed).hexdigest() != row['after']:
        raise RuntimeError('RESTORE_CONFIG_BASE_UNKNOWN: ' + str(p))
    original = config_entries(before)[1]
    applied = config_entries(installed)[1]
    result = None
    if current is not None:
        data = p.read_bytes()
        if hashlib.sha256(data).hexdigest() != current: raise RuntimeError('Configuration changed during restore')
        lines, present = config_entries(data)
        for key in original.keys() | applied.keys():
            old = original.get(key, (-1, None))[1]
            new = applied.get(key, (-1, None))[1]
            if old == new or key not in present: continue
            line, value = present[key]
            matches = value == new or (new in ('true', 'false') and value.casefold() == new)
            if not matches: continue
            ending = '\r\n' if lines[line].endswith('\r\n') else '\n' if lines[line].endswith('\n') else ''
            lines[line] = '' if old is None else lines[line].split('=', 1)[0] + '= ' + old + ending
        result = (b'\xef\xbb\xbf' if data.startswith(b'\xef\xbb\xbf') else b'') + ''.join(lines).encode('utf-8')
        saved = folder / 'preserved-config' / (str(index) + '-' + current)
        preserve_version(p, saved, current)
        row['configConflictBackup'] = str(saved.relative_to(folder))
        row['configConflictSHA256'] = current
        print('RESTORE_CONFIG_SAVED', p, 'backup=' + str(saved))
    row['restoreDisposition'] = 'config-merge'
    row['configRestoreSHA256'] = hashlib.sha256(result).hexdigest() if result is not None else None
    atomic(folder / 'state.json', (json.dumps(state, ensure_ascii=False, indent=2) + '\n').encode())
    game_stopped()
    if sha(p) != current: raise RuntimeError('Configuration changed during restore')
    if result is not None and row['configRestoreSHA256'] != current: atomic(p, result)
    if sha(p) != row['configRestoreSHA256']: raise RuntimeError('Configuration restore hash mismatch')
    print('RESTORE_CONFIG_MERGED', p)

def preflight(game: Path) -> list[tuple[Path, Path | bytes]]:
    if not (game / 'VaM.exe').is_file(): raise ValueError('VaM.exe missing; extract ZIP into the VaM root')
    manifest = json_read(APP / 'components.json')
    plans: list[tuple[Path, Path | bytes]] = []
    for name, rows in manifest['patches'].items():
        p = game / name; current = sha(p)
        if current == rows[0]['target']: continue
        row = next((r for r in rows if r['base'] == current), None)
        if row is None: raise ValueError('UNSUPPORTED_BASE: ' + name + ' SHA256=' + str(current))
        plans.append((p, patched(p.read_bytes(), row)))
    for name, digest in manifest['payload'].items():
        source = APP / 'payload' / name
        if sha(source) != digest: raise ValueError('Damaged payload: ' + name)
        p = game / name
        if (name.startswith('BepInEx/core/') or name == 'winhttp.dll') and p.exists() and sha(p) != digest:
            raise ValueError('BOOTSTRAP_CONFLICT: ' + name)
        plans.append((p, source))
    for name in ('Quest3TriggerUI.dll', 'Quest3TriggerUI.payload.dll'):
        if list((game / 'BepInEx/plugins').rglob(name)): raise ValueError('DUPLICATE_Q3_PLUGIN: ' + name)
    door = game / 'doorstop_config.ini'
    if door.exists() and not re.search(r'targetAssembly\s*=\s*BepInEx[\\/]core[\\/]BepInEx.Preloader.dll', door.read_text('utf-8-sig'), re.I):
        raise ValueError('DOORSTOP_TARGET_CONFLICT')
    updates = managed_configuration(door, game)
    assert updates is not None
    plans.append((door, configuration(door, updates)))
    memory = game / 'BepInEx/config/VaM.Memory.cfg'
    updates = managed_configuration(memory, game)
    assert updates is not None
    plans.append((memory, configuration(memory, updates)))
    ini = game / 'PerformancePatches/SkinMeshPartDLL.ini'
    if not ini.exists():
        n = max(1, min(8, (os.cpu_count() or 2) // 2))
        plans.append((ini, skin_profile(n)))
    return plans

def patch_packages(paths: list[Path], tx: Transaction, work: Path) -> int:
    profiles = json_read(APP / 'naturalis.json')['versions']; count = 0
    for p in paths:
        profile = next((r for r in profiles if r['name'].casefold() == p.name.casefold()), None)
        if not profile: continue
        with zipfile.ZipFile(p) as old:
            infos = old.infolist()
            if len([i for i in infos if i.filename == profile['entry']]) != 1:
                print('NATURALIS_SKIP ambiguous entry', p.name); continue
            source = old.read(profile['entry']); digest = hashlib.sha256(source).hexdigest()
            if digest == profile['target']: continue
            if digest != profile['base']:
                print('NATURALIS_SKIP source hash differs', p.name); continue
            changed = patched(source, profile)
            candidate = work / 'candidate.var'
            with zipfile.ZipFile(candidate, 'w') as new:
                new.comment = old.comment
                for info in infos:
                    if info.filename == profile['entry']: new.writestr(info, changed)
                    else:
                        with old.open(info) as src, new.open(info, 'w', force_zip64=info.file_size >= 2**31) as dst:
                            shutil.copyfileobj(src, dst, 1024 * 1024)
            with zipfile.ZipFile(candidate) as verify:
                if verify.testzip() is not None or verify.namelist() != old.namelist(): raise ValueError('VAR rewrite failed')
        tx.put(p, candidate); candidate.unlink(); count += 1
        print('NATURALIS_PATCHED', p.name)
    return count

def prepare_worker(game: Path, work: Path, plans: list[tuple[Path, Path | bytes]]) -> None:
    """Stage frozen dependencies and reconstructed targets without changing the game."""
    work.mkdir()
    manifest = json_read(APP / 'components.json')
    dependencies = []
    for name, digest in manifest['worker'].items():
        source = APP / name
        if sha(source) != digest: raise ValueError('WORKER_DEPENDENCY_DAMAGED: ' + name)
        shutil.copyfile(source, work / source.name)
        if name.startswith('runtime/worker/'):
            dependencies.append(source.name + '|' + digest)
    for name in ('profiles.json',): shutil.copyfile(APP / 'tools' / name, work / name)
    shutil.copyfile(APP / 'payload/BepInEx/plugins/VaMMemory/VaM.Memory.dll', work / 'VaM.Memory.dll')
    shutil.copyfile(work / 'VaM.Memory.dll', work / 'MODIFIED_FILE.dll')
    sources = dict(plans)
    for name, dest in [('VaM_Data/Managed/Assembly-CSharp.dll', 'Assembly-CSharp.dll'),
                       ('Mono/EmbedRuntime/mono.dll', 'mono.dll')]:
        source = sources.get(game / name, game / name)
        if isinstance(source, bytes): (work / dest).write_bytes(source)
        else: shutil.copyfile(source, work / dest)
    settings(work, 'worker-dependencies.txt', dependencies)
    settings(work, 'portable-settings.txt', [str(game)])


def host(game: Path, work: Path, helper: str, methods: list[str]) -> str:
    game_stopped()
    settings(work, 'worker-helper.txt', [helper])
    argv = [str(work / 'native_port_host.exe'), str(work / 'mono.dll'),
        str(game / 'VaM_Data/Managed'), str(game / 'Mono/etc'), 'v2.0.50727', str(work / 'WorkerBootstrap.dll'),
        ';'.join(map(str, [work, game / 'VaM_Data/Managed']))]
    # Drain both pipes concurrently: show useful progress as work happens, while
    # preserving the full original worker log and error tail.
    stdout: list[bytes] = []
    stderr: list[bytes] = []
    progress = 0
    print('WORKER_START', helper, ','.join(methods), flush=True)
    with subprocess.Popen(argv, cwd=work, stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE) as proc:
        def read_stdout() -> None:
            nonlocal progress
            for line in iter(proc.stdout.readline, b''):
                stdout.append(line)
                text = line.decode('utf-8','replace').rstrip()
                if text.startswith(('SOURCE_CACHE_BUILT','SOURCE_CACHE_REJECTED','TREE_BUILT','TREE_REJECTED')):
                    progress += 1
                    if progress % 64 == 0: print('WORKER_PROGRESS', helper, ','.join(methods), 'processed=' + str(progress), flush=True)
                elif text.startswith(('WORKER_DEPENDENCIES_PASS','PORTABLE_INIT_PASS','SOURCE_CACHE_PASS','OFFLINE_IMPORT_PASS','TREE_BUILD_PASS','OFFLINE_BUILD_RESULT')):
                    print(text, flush=True)
        def read_stderr() -> None:
            for line in iter(proc.stderr.readline, b''): stderr.append(line)
        threads = [threading.Thread(target=read_stdout),threading.Thread(target=read_stderr)]
        for thread in threads: thread.start()
        try:
            with proc.stdin: proc.stdin.write(('\n'.join([*methods, 'QUIT']) + '\n').encode())
            proc.wait(timeout=7200)
        except BaseException:
            proc.kill(); proc.wait(); raise
        finally:
            for thread in threads: thread.join()
            output = b''.join(stdout).decode('utf-8','replace').replace('\r','')
            error = b''.join(stderr).decode('utf-8','replace')
            with (work/'workers.log').open('a',encoding='utf-8') as log:
                log.write(json.dumps(dict(argv=argv,input=methods,exit=proc.returncode),ensure_ascii=False)+'\n'+output+error)
        if proc.returncode or any(v in output for v in ('TOOL_EXCEPTION:', 'OFFLINE_FAILED', 'ACTION_FAILED')):
            raise RuntimeError('WORKER_FAILED: '+output[-3500:]+error[-3500:])
    return output

def settings(work: Path, name: str, rows: list[str]) -> None:
    if any('\n' in x or '\r' in x for x in rows): raise ValueError('Worker line separator in path')
    (work / name).write_text('\n'.join(rows) + '\n', 'utf-8')

def prebuild(game: Path, cache: Path, paths: list[Path], tx: Transaction, work: Path) -> dict:
    worker = work / 'worker'
    native = worker / 'native'; native.mkdir()
    settings(worker, 'source-settings.txt', [str(native), *map(str, paths)])
    output = host(game, worker, 'PortableOffline.dll', ['InitializePortable', 'SourceCaches'])
    match = re.search(r'SOURCE_CACHE_PASS built=(\d+) rejected=(\d+)', output)
    if not match: raise RuntimeError('Source cache completion missing')
    valid = [p for p in paths if all((native / (p.stem + ext)).is_file() for ext in ('.vamcachejson', '.vamcachemeta'))]
    for index,p in enumerate(valid):
        if index % 128 == 0: print('CACHE_COMMIT_PROGRESS',str(index)+'/'+str(len(valid)),flush=True)
        tx.put_pair([(cache / 'PackageJSON' / (p.stem + ext), native / (p.stem + ext))
                     for ext in ('.vamcachejson', '.vamcachemeta')])
    imports = worker / 'imports'; imports.mkdir()
    for sex in ('female', 'male'):
        relevant = [p for p in valid if any(k.startswith('Custom/Atom/Person/Morphs/' + sex + '/') and k.endswith('.vmi')
                    for k in json_read(native / (p.stem + '.vamcachejson')))]
        settings(worker, 'full-import-settings.txt', ['Custom/Atom/Person/Morphs/' + sex, str(imports),
            *[str(p) + '|' + str(cache / 'PackageJSON' / (p.stem + '.vamcachejson')) + '|False' for p in relevant]])
        host(game, worker, 'PortableOffline.dll', ['InitializePortable', 'Offline', 'Drop'])
    receipts = worker / 'receipts'; receipts.mkdir()
    classifier_names = {x.strip() for x in re.findall(r'^CLASSIFICATION_PACKAGE (.+)$', output, re.M)}
    classifier_paths = [p for p in valid if p.stem in classifier_names]
    for profile in json_read(APP / 'tools/profiles.json'):
        for start in range(0, len(classifier_paths), 32):
            rows = [str(receipts), str(worker / profile['assembly']), profile['method'], profile['fingerprint'],
                    '512', '65536', str(len(profile['regions'])),
                    *[','.join(map(str, r)) for r in profile['regions']], *map(str, classifier_paths[start:start + 32])]
            settings(worker, 'offline-settings.txt', rows)
            host(game, worker, 'OfflineSmallBuilder.dll', ['Run'])
    trees = worker / 'trees'; trees.mkdir()
    tree_rejected = tree_skipped = 0
    for start,end in ((0,min(32,len(valid))),(32,len(valid))):
        if start>=end: continue
        # Key is SHA256(source bytes); these are the exact bytes copied by put_pair,
        # and staging avoids game-cache path/alias resolution problems.
        batch = valid[start:end]
        settings(worker, 'tree-settings.txt', [str(trees), *[str(native / (p.stem + '.vamcachejson')) for p in batch]])
        tree_output = host(game, worker, 'PortableOffline.dll', ['InitializePortable', 'PortableTrees'])
        tree_match = re.search(r'TREE_BUILD_PASS built=(\d+) rejected=(\d+)',tree_output)
        if not tree_match: raise RuntimeError('Tree cache completion missing')
        tree_rejected += int(tree_match[2])
        rejected_lines = [line for line in tree_output.splitlines() if line.startswith('TREE_REJECTED ')]
        if (start==0 and int(tree_match[1])==0 and int(tree_match[2])==len(batch)
            and len(rejected_lines)==len(batch)
            and all(line.endswith('|System.IO.DirectoryNotFoundException') for line in rejected_lines)):
            tree_skipped=len(valid)-len(batch)
            print('TREE_PREBUILD_FALLBACK systemic path failure; lazy runtime cache; skipped='+str(tree_skipped),flush=True)
            break
    built = {}
    for name, source in [('MorphImports', imports), ('ClassificationReceipts', receipts), ('PackageTrees', trees)]:
        files = [p for p in source.rglob('*') if p.is_file()]
        for p in files: tx.put(cache / 'VaMMemory' / name / p.relative_to(source), p)
        built[name] = len(files)
    built.update(nativeJSON=len(valid), rejected=int(match[2]), treeRejected=tree_rejected, treeDeferred=tree_skipped)
    shutil.copyfile(worker / 'workers.log', tx.folder / 'workers.log')
    return built

def prebuild_identity(paths: list[Path], game: Path, cache: Path) -> str:
    manifest = json_read(APP / 'components.json')
    producer = [manifest['worker'],manifest['payload'].get('BepInEx/plugins/VaMMemory/VaM.Memory.dll'),
                manifest.get('installerVersion'), manifest['patches']]
    fingerprint = hashlib.sha256(json.dumps([str(game),str(cache),'suite-prebuild-v1',producer],sort_keys=True).encode())
    for path in paths:
        st=path.stat()
        fingerprint.update(json.dumps([str(path),st.st_size,st.st_mtime_ns],ensure_ascii=False).encode('utf-8')+b'\0')
    return fingerprint.hexdigest()

def reuse_prebuild(receipt: Path | None, identity: str, cache: Path) -> dict | None:
    if receipt is None or not receipt.is_file(): return None
    try:
        data=json_read(receipt)
        if data['identity']!=identity or not data['outputs']: return None
        for rel,digest in data['outputs'].items():
            p=cache/rel
            if Path(rel).is_absolute() or '..' in Path(rel).parts or not Transaction.derived_cache(p,cache) or p.is_symlink() or not p.resolve().is_relative_to(cache.resolve()) or sha(p)!=digest:
                return None
        built=dict(data['built'])
        print('PREBUILD_REUSE_PASS verifiedOutputs='+str(len(data['outputs'])),flush=True)
        return built
    except (OSError, ValueError, KeyError, TypeError, AttributeError): return None

def record_prebuild(receipt: Path | None, identity: str, tx: Transaction, cache: Path, start: int, built: dict) -> None:
    if receipt is None or built.get('treeDeferred',0) or built.get('treeRejected',0) or built.get('rejected',0): return
    # Include unchanged generated native/cache artifacts as well: if any expected
    # output was not transactionally written, do not claim a complete reusable run.
    outputs={}
    for row in tx.state['entries'][start:]:
        p=Path(row['path'])
        if Transaction.derived_cache(p,cache): outputs[str(p.relative_to(cache))]=row['after']
    expected=2*built['nativeJSON']+built['MorphImports']+built['ClassificationReceipts']+built['PackageTrees']
    if len(outputs)!=expected or not outputs: return
    try: atomic(receipt,(json.dumps(dict(identity=identity,outputs=outputs,built=built),ensure_ascii=False)+'\n').encode('utf-8'))
    except OSError as error: print('PREBUILD_RECEIPT_WARNING',error,flush=True)

def command(argv: list[str], allow_keep: bool = False) -> subprocess.CompletedProcess:
    game_stopped()
    result = subprocess.run(argv, capture_output=True, timeout=7200)
    if result.returncode and not (allow_keep and result.returncode == 3):
        raise RuntimeError('CONVERTER_FAILED: ' + subprocess.list2cmdline(argv) + '\n' + result.stdout.decode('mbcs', 'replace')[-2000:])
    return result

def convert_bc7(cache: Path, tx: Transaction, work: Path) -> dict:
    compatibility = str(APP / 'tools/Bc7Compat.exe'); tool = str(APP / 'tools/texconv.exe')
    count = skipped = saved = 0
    started = last_report = time.monotonic()
    paths = list(cache.rglob('*_C.vamcache'))
    total = len(paths)
    print(f'BC7_PROGRESS processed=0 total={total} converted=0 elapsedSeconds=0', flush=True)
    def progress_paths():
        nonlocal last_report
        for processed, data in enumerate(paths, 1):
            yield data  # Resume only after the candidate succeeded or was intentionally skipped.
            now = time.monotonic()
            if processed == total or now - last_report >= 0.2:
                print(f'BC7_PROGRESS processed={processed} total={total} converted={count} elapsedSeconds={max(0, int(now-started))}', flush=True)
                last_report = now
    for data in progress_paths():
        # Never scan backup files, or other named textures/normal/mask caches.
        if 'VaMMemory' in data.relative_to(cache).parts: continue
        meta = Path(str(data) + 'meta')
        if not meta.is_file(): skipped += 1; continue
        j = json_read(meta); fmt = j.get('format'); length = data.stat().st_size
        if fmt not in ('RGB24', 'RGBA32') or not 256 * 1024 <= length <= 256 * 1024 * 1024:
            skipped += 1; continue
        width, height = int(j['width']), int(j['height'])
        if not 1 <= width <= 16384 or not 1 <= height <= 16384: skipped += 1; continue
        bpp = 3 if fmt == 'RGB24' else 4; w, h = width, height; raw = 0; mips = 0
        for n in range(1, 16):
            raw += w * h * bpp
            if raw == length: mips = n; break
            if w == h == 1: break
            w, h = max(1, w // 2), max(1, h // 2)
        if not mips: skipped += 1; continue
        result = command([compatibility, 'source', str(data), str(width), str(height), str(mips), str(bpp)], True)
        if result.returncode == 3: skipped += 1; continue
        result = command([compatibility, 'plan', str(data), str(width), str(height), str(mips), str(length)], True)
        if result.returncode == 3: skipped += 1; continue
        tw, th, tm, expected = map(int, result.stdout.decode().split())
        with tempfile.TemporaryDirectory(prefix='bc7-', dir=work) as temp:
            stage = Path(temp); source = stage / 'input.dds'; out = stage / 'encoded'; verify = stage / 'decoded'
            out.mkdir(); verify.mkdir()
            command([compatibility, 'input', str(data), str(width), str(height), str(mips), str(bpp), str(source)])
            command([tool, '-nologo', '-dx10', '-f', 'BC7_UNORM', '-bcmax', '-aw', '1024', '-w', str(tw), '-h', str(th), '-m', str(tm), '-o', str(out), str(source)])
            encoded = out / 'input.DDS'
            command([tool, '-nologo', '-dx10', '-f', 'R8G8B8A8_UNORM', '-m', str(tm), '-o', str(verify), str(encoded)])
            result = command([compatibility, 'decoded', str(verify / 'input.DDS'), str(tw), str(th), str(tm)], True)
            if result.returncode == 3: skipped += 1; continue
            payload, metadata = stage / 'data.raw', stage / 'metadata.json'
            command([compatibility, 'extract', str(encoded), str(tw), str(th), str(tm), str(payload)])
            command([compatibility, 'metadata', str(meta), str(tw), str(th), str(tm), str(metadata)])
            if payload.stat().st_size != expected or expected >= length: raise ValueError('BC7 saving/length mismatch')
            tx.put_pair([(data, payload), (meta, metadata)]); count += 1; saved += length - expected
            print('BC7_CONVERTED', data.name, 'savedBytes=' + str(length - expected))
    return dict(converted=count, skipped=skipped, savedBytes=saved)

def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument('action', choices=['install', 'restore', 'check'])
    parser.add_argument('--root', type=Path, default=APP.parent)
    parser.add_argument('--no-bc7', action='store_true')
    parser.add_argument('--skip-prebuild', action='store_true')
    parser.add_argument('--prebuild-receipt', type=Path)
    args = parser.parse_args(); game = Path(os.path.abspath(args.root))
    game_stopped(); cache = cache_root(game)
    mutex = ctypes.windll.kernel32.CreateMutexW
    mutex.argtypes = [ctypes.c_void_p, ctypes.c_bool, ctypes.c_wchar_p]; mutex.restype = ctypes.c_void_p
    handle = mutex(None, False, 'Local\\VaMAcceleration_' + hashlib.sha256(str(game).casefold().encode()).hexdigest())
    if not handle: raise ctypes.WinError()
    if ctypes.windll.kernel32.GetLastError() == 183:
        ctypes.windll.kernel32.CloseHandle(ctypes.c_void_p(handle)); raise RuntimeError('INSTALLER_ALREADY_RUNNING')
    tx = None
    try:
        backup_root = game / 'VaMAcceleration/backups'
        unfinished = [p for p in backup_root.glob('*/state.json') if json_read(p)['status'] == 'installing']
        if args.action == 'restore':
            pending = [p for p in backup_root.glob('*/state.json') if json_read(p)['status'] != 'restored']
            if not pending: print('RESTORE_PASS files=0'); return 0
            folder = sorted(p.parent for p in pending)[-1]
            count = Transaction.restore(folder, game)
            print('RESTORE_PASS files=' + str(count)); return 0
        if unfinished: raise RuntimeError('INTERRUPTED_TRANSACTION: run Restore_VaM_Acceleration.bat first')
        plans = preflight(game); paths = catalog(game / 'AddonPackages')
        print('TARGET_ROOT', game); print('CACHE_ROOT', cache); print('CATALOG packages=' + str(len(paths)))
        with tempfile.TemporaryDirectory(prefix='stage-', dir=APP) as temp:
            work = Path(temp)
            try:
                print('STAGE worker-preflight package=' + json_read(APP / 'components.json')['installerVersion'])
                prepare_worker(game, work / 'worker', plans)
                output = host(game, work / 'worker', 'PortableOffline.dll', ['CheckDependencies', 'InitializePortable'])
                if 'PORTABLE_INIT_PASS' not in output: raise RuntimeError('Worker initialization completion missing')
                print('WORKER_PREFLIGHT_PASS gameWrites=0')
                if args.action == 'check': print('CHECK_PASS planned=' + str(len(plans)) + ' writes=0'); return 0
                folder = backup_root / (time.strftime('%Y%m%d-%H%M%S') + '-' + str(os.getpid()))
                tx = Transaction(game, cache, folder)
                print('STAGE install-files')
                for p, source in plans: tx.put(p, source)
                for name in SUBDIRS: (cache / 'VaMMemory' / name).mkdir(parents=True, exist_ok=True)
                packages = patch_packages(paths, tx, work)
                print('STAGE prebuild-caches')
                if args.skip_prebuild:
                    built=dict(skipped=True,nativeJSON=0,rejected=0,MorphImports=0,ClassificationReceipts=0,PackageTrees=0)
                    print('PREBUILD_DEFERRED: caches build on demand during game use',flush=True)
                else:
                    identity=prebuild_identity(paths,game,cache)
                    built=reuse_prebuild(args.prebuild_receipt,identity,cache)
                    if built is None:
                        start=len(tx.state['entries'])
                        built=prebuild(game,cache,paths,tx,work)
                        record_prebuild(args.prebuild_receipt,identity,tx,cache,start,built)
                bc7 = convert_bc7(cache, tx, work) if not args.no_bc7 else dict(converted=0, skipped=0, savedBytes=0)
            finally:
                log = work / 'worker/workers.log'
                if log.is_file():
                    logs = APP / 'logs'; logs.mkdir(exist_ok=True)
                    dest = logs / (time.strftime('%Y%m%d-%H%M%S') + '-' + str(os.getpid()) + '.log')
                    shutil.copyfile(log, dest); print('WORKER_LOG', dest)
        tx.state.update(status='complete', caches=built, bc7=bc7, naturalisPatched=packages); tx.save()
        print('INSTALL_PASS version=1.8.26 ' + json.dumps(dict(caches=built, bc7=bc7, naturalisPatched=packages), sort_keys=True))
        print('BACKUP', folder)
        return 0
    except Exception:
        if tx is not None:
            try: print('FAILURE_ROLLBACK files=' + str(Transaction.restore(tx.folder, game)))
            except Exception as error: print('ROLLBACK_PENDING', error)
        raise
    finally: ctypes.windll.kernel32.CloseHandle(ctypes.c_void_p(handle))

if __name__ == '__main__':
    try: sys.exit(main())
    except Exception as e:
        print('TOOL_EXCEPTION:', str(e)); sys.exit(70)

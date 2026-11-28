"""
Lumi – Import ins Unreal-Projekt (im Editor ausführen: Werkzeuge > Python-Skript ausführen … > Content/Python/import_lumi.py,
oder in der Ausgabe-Konsole auf "Python" umstellen und eingeben:  py "Content/Python/import_lumi.py").

Was passiert:
  1. Import/Models/*.glb           -> /Game/Lumi/Models/<Name>/          (Lumi, Funken, Mondstein, Herz, Kiste …)
  2. Import/W<w>_<level>.glb       -> /Game/Lumi/Levels/W<w>_<level>/Scene/   (Szenerie in Kacheln + Gelände)
  3. Import/W<w>_<level>_<X>.glb   -> /Game/Lumi/Levels/W<w>_<level>/<X>/     (Gegner-Typen, Figuren, Boss)
  4. Kollision aller Meshes = "komplex als einfach" (Lumi läuft exakt auf der sichtbaren Oberfläche)
  (Eine eigene Map ist nicht nötig: das Spiel startet in der leeren Engine-Map und baut jedes Level aus den JSON-Daten auf.)

Optionen über Umgebungsvariablen (vor dem Start des Editors setzen) oder unten direkt ändern:
  LUMI_ONLY=W0_Reich,W0_0   nur diese Level importieren (schneller zum Testen)
  LUMI_NANITE=1             Nanite für die Szenerie einschalten
  LUMI_SKIP_EXISTING=1      bereits importierte Level überspringen
"""
import os
import unreal

PROJECT = unreal.Paths.convert_relative_path_to_full(unreal.Paths.project_dir())
IMPORT_DIR = os.path.join(PROJECT, "Import")
ONLY = [s for s in os.environ.get("LUMI_ONLY", "").split(",") if s]
NANITE = os.environ.get("LUMI_NANITE", "0") == "1"
SKIP_EXISTING = os.environ.get("LUMI_SKIP_EXISTING", "0") == "1"

asset_tools = unreal.AssetToolsHelpers.get_asset_tools()
eal = unreal.EditorAssetLibrary


def log(msg):
    unreal.log("[Lumi] " + msg)


def import_glb(path, dest):
    task = unreal.AssetImportTask()
    task.set_editor_property("filename", path)
    task.set_editor_property("destination_path", dest)
    task.set_editor_property("automated", True)
    task.set_editor_property("replace_existing", True)
    task.set_editor_property("save", True)
    asset_tools.import_asset_tasks([task])
    return list(task.get_editor_property("imported_object_paths") or [])


def fix_meshes(dest, nanite):
    """Kollision 'komplex als einfach' (und optional Nanite) für alle Static Meshes unter dest."""
    n = 0
    for p in eal.list_assets(dest, recursive=True, include_folder=False):
        a = eal.load_asset(p)
        if not isinstance(a, unreal.StaticMesh):
            continue
        body = a.get_editor_property("body_setup")
        if body:
            body.set_editor_property("collision_trace_flag", unreal.CollisionTraceFlag.CTF_USE_COMPLEX_AS_SIMPLE)
        if nanite:
            ns = a.get_editor_property("nanite_settings")
            ns.set_editor_property("enabled", True)
            a.set_editor_property("nanite_settings", ns)
        eal.save_loaded_asset(a)
        n += 1
    return n


def main():
    if not os.path.isdir(IMPORT_DIR):
        unreal.log_error("[Lumi] Ordner fehlt: %s – zuerst im Web-Projekt 'npm run export:unreal' ausführen." % IMPORT_DIR)
        return

    files = sorted(f for f in os.listdir(IMPORT_DIR) if f.lower().endswith(".glb"))
    models_dir = os.path.join(IMPORT_DIR, "Models")
    models = sorted(f for f in os.listdir(models_dir) if f.lower().endswith(".glb")) if os.path.isdir(models_dir) else []
    total = len(files) + len(models)

    with unreal.ScopedSlowTask(total, "Lumi wird importiert …") as task:
        task.make_dialog(True)

        for f in models:
            if task.should_cancel():
                return
            name = os.path.splitext(f)[0]
            task.enter_progress_frame(1, "Modell " + name)
            dest = "/Game/Lumi/Models/" + name
            if SKIP_EXISTING and eal.does_directory_exist(dest) and eal.list_assets(dest):
                continue
            import_glb(os.path.join(models_dir, f), dest)
            fix_meshes(dest, False)
            log("Modell %s importiert" % name)

        for f in files:
            if task.should_cancel():
                return
            base = os.path.splitext(f)[0]                 # W0_Reich, W0_3, W0_Reich_Enemy_nebling, W1_5_Boss …
            parts = base.split("_")
            level = "_".join(parts[:2])                    # W0_Reich / W0_3
            extra = "_".join(parts[2:])                    # Enemy_nebling / Npc_2 / Boss / ""
            if ONLY and level not in ONLY:
                task.enter_progress_frame(1)
                continue
            task.enter_progress_frame(1, "%s %s" % (level, extra or "Szenerie"))
            dest = "/Game/Lumi/Levels/%s/%s" % (level, extra or "Scene")
            if SKIP_EXISTING and eal.does_directory_exist(dest) and eal.list_assets(dest):
                continue
            import_glb(os.path.join(IMPORT_DIR, f), dest)
            n = fix_meshes(dest, NANITE and not extra)
            log("%s -> %s (%d Meshes)" % (f, dest, n))

    log("Fertig. Jetzt auf 'Spielen' drücken (Alt+P) oder das Spiel packen (siehe SETUP-UNREAL.md).")


main()

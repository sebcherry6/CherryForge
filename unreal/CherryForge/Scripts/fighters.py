# Builds Temper and Kiln as MetaHumans and hooks them up to the fight. Run in the editor, one stage at a time,
# through a script request (see Content/Python/init_unreal.py) - "fighters:create" and so on:
#
#   create   copy each fighter's preset into /Game/MetaHumans/Characters, and log what can be changed on it
#   style    body, hair, beard and clothes
#   cloud    download the high resolution textures and rig the face (Epic's servers - needs the Epic login)
#   build    assemble the Blueprints (UE Optimized, Medium) and make each fighter's Look
#   animations  import the Mixamo clips in Saved/MixamoFBX, move them onto the MetaHuman skeleton and file them
#               under /Game/Fighters/temper/Animations by fight animation name
#
# Any stage can be run again; it carries on from what's already there.

import math
import os
from contextlib import contextmanager

import unreal

PRESETS = "/MetaHumanCharacter/Optional/Presets"
GROOMS = "/MetaHumanCharacter/Optional/Grooms/Bindings"
OUTFIT = "/MetaHumanCharacter/Optional/Clothing/WI_DefaultGarment"
LOCOMOTION = "/MetaHumanCharacter/Optional/Animation/UEFNAnimPreset/Locomotion"
CHARACTERS = "/Game/MetaHumans/Characters"
BUILD = "/Game/MetaHumans"

# body: centimetres, except muscularity and fat, which are the body model's own scale (about -2.5 to 2.5,
# 0 being average). Everything's kept inside what the model allows. Heights come from the fight's hitboxes.
FIGHTERS = {
    "Temper": {
        "id": "temper",
        "preset": "Victor",
        # Kade Vorhal - ex-security, lean and quick
        "body": {"height": 189, "muscularity": 1.2, "fat": -1.2, "across_shoulder": 40, "chest": 104,
                 "waist": 79, "bicep": 35, "forearm": 30},
        "grooms": {"Hair": "Hair/WI_Hair_S_BrushCut", "Beard": "Beards/WI_Beard_S_Stubble",
                   "Mustache": "Mustaches/WI_Mustache_S_Stubble"},
        "hair": {"Melanin": 0.92, "Redness": 0.2, "Whiteness": 0.0},
        # black shirt and shorts, with a red trim for player one's colour
        "clothes": {"PrimaryColorShirt": (0.02, 0.02, 0.025), "SecondaryColorShirt": (0.35, 0.02, 0.02),
                    "PrimaryColorShort": (0.03, 0.03, 0.035), "SecondaryColorShort": (0.35, 0.02, 0.02)},
    },
    "Kiln": {
        "id": "kiln",
        "preset": "Walter",
        # Otto Brennan - forty years on the furnaces, the heavyweight
        "body": {"height": 202, "muscularity": 0.8, "fat": 1.6, "across_shoulder": 44, "chest": 130,
                 "waist": 118, "bicep": 42, "forearm": 33, "neck": 47, "thigh": 66, "calf": 44},
        "grooms": {"Hair": "Hair/WI_Hair_S_BaldingStubble", "Beard": "Beards/WI_Beard_L_Full",
                   "Mustache": "Mustaches/WI_Mustache_L_Full", "Eyebrows": "Eyebrows/WI_Eyebrows_L_Scraggly"},
        # grey going white, after forty years of furnace heat
        "hair": {"Melanin": 0.35, "Redness": 0.1, "Whiteness": 0.75},
        # scorched work colours
        "clothes": {"PrimaryColorShirt": (0.22, 0.07, 0.02), "SecondaryColorShirt": (0.05, 0.04, 0.03),
                    "PrimaryColorShort": (0.06, 0.045, 0.035), "SecondaryColorShort": (0.22, 0.07, 0.02)},
    },
}

_LOG = os.path.join(unreal.Paths.convert_relative_path_to_full(unreal.Paths.project_dir()),
                    "Saved", "ScriptRequests", "requests.log")


def log(message):
    unreal.log(f"[fighters] {message}")
    with open(_LOG, "a", encoding="utf-8") as file:
        file.write(message + "\n")


def _subsystem():
    return unreal.get_editor_subsystem(unreal.MetaHumanCharacterEditorSubsystem)


def _not_playing():
    # Unreal won't touch assets while a game is running in the editor
    if unreal.get_editor_subsystem(unreal.LevelEditorSubsystem).is_in_play_in_editor():
        raise RuntimeError("PLAYING - the editor is in Play mode; stop it and run this again")


@contextmanager
def _editing(character):
    subsystem = _subsystem()
    # open in the MetaHuman Creator already - work on it there, and leave it open
    if subsystem.is_object_added_for_editing(character):
        yield subsystem
        return
    if not subsystem.try_add_object_to_edit(character):
        raise RuntimeError(f"Can't edit {character.get_name()}")
    try:
        yield subsystem
    finally:
        if subsystem.is_object_added_for_editing(character):
            subsystem.remove_object_to_edit(character)


def _character(name):
    path = f"{CHARACTERS}/{name}"
    if not unreal.EditorAssetLibrary.does_asset_exist(path):
        raise RuntimeError(f"{path} isn't there - run fighters:create first")
    return unreal.load_asset(path)


def _key(text):
    # constraint names as the editor shows them, "Across Shoulder" -> across_shoulder
    return str(text).lower().replace(" ", "_").replace("/", "_")


def _value(param):
    for getter in ("get_float", "get_color", "get_bool", "get_int"):
        if hasattr(param, getter):
            try:
                return getattr(param, getter)()
            except Exception:
                pass
    return "?"


def _describe(name, character, subsystem):
    for constraint in subsystem.get_body_constraints(character):
        log(f"  body {_key(constraint.name)}: target {constraint.target_measurement:.1f} "
            f"(range {constraint.min_measurement:.1f}-{constraint.max_measurement:.1f}, active {constraint.is_active})")
    subsystem.assemble_for_preview(character=character)
    instance = character.internal_collection.default_instance
    for selection in instance.get_slot_selections():
        log(f"  slot {selection.slot_name}: {selection.selected_item}")
        path = unreal.MetaHumanPaletteItemPath(item_key=selection.selected_item)
        for param in instance.get_instance_parameters(item_path=path):
            log(f"    {param.name} = {_value(param)}")


def create():
    _not_playing()
    for name, fighter in FIGHTERS.items():
        path = f"{CHARACTERS}/{name}"
        if unreal.EditorAssetLibrary.does_asset_exist(path):
            character = unreal.load_asset(path)
            log(f"{name}: already there")
        else:
            character = unreal.EditorAssetLibrary.duplicate_asset(f"{PRESETS}/{fighter['preset']}", path)
            if character is None:
                raise RuntimeError(f"Couldn't copy the {fighter['preset']} preset to {path}")
            unreal.EditorAssetLibrary.save_loaded_asset(character)
            log(f"{name}: made from the {fighter['preset']} preset")
        with _editing(character) as subsystem:
            _describe(name, character, subsystem)


def _wear(character, slot, asset_path):
    item = unreal.load_asset(asset_path)
    if item is None:
        raise RuntimeError(f"No wardrobe item at {asset_path}")
    collection = character.internal_collection
    key = collection.try_add_item_from_wardrobe_item(slot, item)
    collection.default_instance.set_single_slot_selection(slot, key)
    return key


def _set_body(character, subsystem, wanted):
    # looping over the array Unreal hands back gives copies, so the changed copies are what goes back
    constraints = []
    for constraint in subsystem.get_body_constraints(character):
        key = _key(constraint.name)
        if key in wanted:
            constraint.is_active = True
            constraint.target_measurement = min(max(wanted[key], constraint.min_measurement), constraint.max_measurement)
        constraints.append(constraint)
    subsystem.set_body_constraints(character, constraints)
    subsystem.commit_body_state(character)


def _preview_parameters(character, subsystem):
    # the assembled preview is where the hair and clothes parameters live, by slot
    subsystem.assemble_for_preview(character=character)
    instance = subsystem.get_preview_collection(character).default_instance
    for selection in instance.get_slot_selections():
        path = unreal.MetaHumanPaletteItemPath(item_key=selection.selected_item)
        yield str(selection.slot_name), instance.get_instance_parameters(item_path=path)


def style():
    _not_playing()
    for name, fighter in FIGHTERS.items():
        character = _character(name)

        # what they wear goes on the asset first, the way Epic's examples do it
        for slot, item in fighter["grooms"].items():
            _wear(character, slot, f"{GROOMS}/{item}.{item.split('/')[-1]}")
        _wear(character, "Outfits", f"{OUTFIT}.{OUTFIT.split('/')[-1]}")

        with _editing(character) as subsystem:
            _set_body(character, subsystem, fighter["body"])

            for slot, params in _preview_parameters(character, subsystem):
                for param in params:
                    key = str(param.name)
                    if slot in ("Hair", "Beard", "Mustache", "Eyebrows") and key in fighter["hair"]:
                        param.set_float(value=fighter["hair"][key])
                    elif slot == "Outfits" and key in fighter["clothes"]:
                        param.set_color(value=unreal.LinearColor(*fighter["clothes"][key], 1.0))
            # hands the preview's changes back to the character itself
            subsystem.on_edit_preview_collection(character)

            log(f"{name}: styled")
            heights = {_key(c.name): round(c.target_measurement, 1) for c in subsystem.get_body_constraints(character)
                       if c.is_active}
            log(f"  active body targets: {heights}")
            for slot, params in _preview_parameters(character, subsystem):
                log(f"  {slot}: " + ", ".join(f"{p.name}={_value(p)}" for p in params
                                              if str(p.name) in fighter["hair"] or str(p.name) in fighter["clothes"]))
        unreal.EditorAssetLibrary.save_loaded_asset(character)


def show():
    # opens each fighter in the MetaHuman Creator, to have a look at them
    _not_playing()
    editors = unreal.get_editor_subsystem(unreal.AssetEditorSubsystem)
    for name in FIGHTERS:
        editors.open_editor_for_assets([_character(name)])
    log("opened in the MetaHuman Creator")


def cloud():
    _not_playing()
    for name in FIGHTERS:
        character = _character(name)
        with _editing(character) as subsystem:
            textures = unreal.MetaHumanCharacterTextureRequestParams()
            textures.blocking = True
            textures.report_progress = False
            log(f"{name}: downloading textures")
            subsystem.request_texture_sources(character, textures)

            rig = unreal.MetaHumanCharacterAutoRiggingRequestParams()
            rig.blocking = True
            rig.report_progress = False
            rig.rig_type = unreal.MetaHumanRigType.JOINTS_ONLY
            log(f"{name}: rigging the face")
            subsystem.request_auto_rigging(character, rig)

            log(f"{name}: ready to build: {subsystem.can_build_meta_human(character, True)}")
        unreal.EditorAssetLibrary.save_loaded_asset(character)


def _blueprint_class(name):
    wanted = f"BP_{name}"
    for path in unreal.EditorAssetLibrary.list_assets(BUILD, recursive=True):
        if path.split("/")[-1].split(".")[0] == wanted:
            return unreal.EditorAssetLibrary.load_blueprint_class(path.split(".")[0])
    return None


def _make_look(name, fighter, height):
    folder = f"/Game/Fighters/{fighter['id']}"
    path = f"{folder}/Look"
    if unreal.EditorAssetLibrary.does_asset_exist(path):
        look = unreal.load_asset(path)
    else:
        factory = unreal.DataAssetFactory()
        factory.set_editor_property("data_asset_class", unreal.CFFighterLook)
        look = unreal.AssetToolsHelpers.get_asset_tools().create_asset("Look", folder, unreal.CFFighterLook, factory)

    character = _blueprint_class(name)
    if character is None:
        raise RuntimeError(f"No BP_{name} under {BUILD} - did the build work?")
    look.set_editor_property("character", character)

    # the body model can't always reach the fight's height, so scale up what's missing
    wanted = fighter["body"]["height"]
    look.set_editor_property("scale", round(wanted / height, 3) if height > 0 and height < wanted - 0.5 else 1.0)

    # until there are fight animations: MetaHuman's own idle and walks, which are already on its skeleton
    animations = look.get_editor_property("animations")
    for fight_name, clip in (("stand", "AS_MH_Neutral_Stand_Idle_Loop"), ("walk-forward", "AS_MH_Neutral_Walk_Loop_F"),
                             ("walk-back", "AS_MH_Neutral_Walk_Loop_B"), ("run", "AS_MH_Neutral_Run_Loop_F")):
        sequence = unreal.load_asset(f"{LOCOMOTION}/{clip}")
        if sequence is not None and fight_name not in animations:
            animations[fight_name] = sequence
    look.set_editor_property("animations", animations)

    # Kiln borrows Temper's fight animations until he has his own
    if fighter["id"] != "temper":
        look.set_editor_property("animation_folder", unreal.DirectoryPath(path="/Game/Fighters/temper/Animations"))

    unreal.EditorAssetLibrary.save_loaded_asset(look)
    log(f"{name}: Look at {path} -> {character.get_name()}, scale {look.get_editor_property('scale')}")


def build(only=None):
    _not_playing()
    for name, fighter in FIGHTERS.items():
        if only and name not in only:
            continue
        character = _character(name)
        with _editing(character) as subsystem:
            # the tallest the body model goes - anything past that comes from scaling in the Look
            height = next((min(fighter["body"]["height"], c.max_measurement)
                           for c in subsystem.get_body_constraints(character) if _key(c.name) == "height"), 0.0)
            if not subsystem.can_build_meta_human(character, True):
                log(f"{name}: can't build yet - run fighters:cloud first (see the log for why)")
                continue
            params = unreal.MetaHumanCharacterEditorBuildParameters()
            params.pipeline_type = unreal.MetaHumanDefaultPipelineType.OPTIMIZED
            params.pipeline_quality = unreal.MetaHumanQualityLevel.MEDIUM
            params.absolute_build_path = BUILD
            params.common_folder_path = f"{BUILD}/Common"
            log(f"{name}: building")
            try:
                subsystem.build_meta_human(character=character, params=params)
            except RuntimeError as error:
                # Python turns any error the build logs into an exception, even ones it carries on past (the
                # shared face control rig complains about a link it can't break) - so check what it made
                log(f"{name}: build reported: {error}")
        unreal.EditorAssetLibrary.save_directory(BUILD, only_if_is_dirty=True, recursive=True)
        if _blueprint_class(name) is None:
            log(f"{name}: no BP_{name} after the build")
            continue
        _make_look(name, fighter, height)



def check():
    # what the scripts can see of each character - for working out why something didn't take
    _not_playing()
    subsystem = _subsystem()
    for name in FIGHTERS:
        character = _character(name)
        with _editing(character):
            subsystem.assemble_for_preview(character=character)
            for label, collection in (("own", character.internal_collection),
                                      ("preview", subsystem.get_preview_collection(character))):
                instance = collection.default_instance
                paths = instance.get_instance_parameter_item_paths()
                log(f"{name} {label}: assembled {instance.is_assembled()}, {len(paths)} items with parameters")
                for path in paths:
                    params = instance.get_instance_parameters(item_path=path)
                    log(f"    {path}: {', '.join(f'{p.name}={_value(p)}' for p in params)}")


def build_kiln():
    # building two MetaHumans in one go can run a 16 GB machine out of memory, so one at a time works too
    build(only=["Kiln"])


MIXAMO = "/Game/Fighters/_Mixamo"
ANIMATIONS = "/Game/Fighters/temper/Animations"

# Kiln shares Temper's folder, but a few clips suit the big man better - these go in his Look's own map
KILN_PICKS = {"stand": "fighting-idle", "get-up": "get-up-slow", "intro": "looking", "taunt": "intro",
              "fall": "sweep-fall"}


def _fbx_folder():
    return os.path.join(unreal.Paths.convert_relative_path_to_full(unreal.Paths.project_dir()), "Saved", "MixamoFBX")


def _import(files, destination, skeleton=None):
    tasks = []
    for file in files:
        options = unreal.FbxImportUI()
        options.set_editor_property("import_materials", False)
        options.set_editor_property("import_textures", False)
        if skeleton is None:
            options.set_editor_property("import_mesh", True)
            options.set_editor_property("import_as_skeletal", True)
            options.set_editor_property("import_animations", False)
            options.set_editor_property("mesh_type_to_import", unreal.FBXImportType.FBXIT_SKELETAL_MESH)
        else:
            options.set_editor_property("import_mesh", False)
            options.set_editor_property("import_animations", True)
            options.set_editor_property("skeleton", skeleton)
            options.set_editor_property("mesh_type_to_import", unreal.FBXImportType.FBXIT_ANIMATION)
            options.anim_sequence_import_data.set_editor_property("import_bone_tracks", True)
            options.anim_sequence_import_data.set_editor_property("remove_redundant_keys", False)
        task = unreal.AssetImportTask()
        task.set_editor_property("filename", file)
        task.set_editor_property("destination_path", destination)
        task.set_editor_property("destination_name", os.path.splitext(os.path.basename(file))[0].replace("-", "_"))
        task.set_editor_property("automated", True)
        task.set_editor_property("replace_existing", True)
        task.set_editor_property("save", True)
        task.set_editor_property("options", options)
        tasks.append(task)
    for task in tasks:
        # one at a time - Python turns any complaint during an import into an exception, and a clip with an odd
        # bone or two (Mixamo's characters don't all match) shouldn't stop the rest
        try:
            unreal.AssetToolsHelpers.get_asset_tools().import_asset_tasks([task])
        except RuntimeError as error:
            log(f"  {os.path.basename(task.get_editor_property('filename'))}: {str(error).splitlines()[0]}")
    return [path for task in tasks for path in task.get_editor_property("imported_object_paths")]


def _asset(path, asset_class, factory):
    folder, name = path.rsplit("/", 1)
    if unreal.EditorAssetLibrary.does_asset_exist(path):
        return unreal.load_asset(path)
    return unreal.AssetToolsHelpers.get_asset_tools().create_asset(name, folder, asset_class, factory)


def _mixamo_rig(mesh):
    path = f"{MIXAMO}/IK_Mixamo"
    if unreal.EditorAssetLibrary.does_asset_exist(path):
        unreal.EditorAssetLibrary.delete_asset(path)
    rig = _asset(path, unreal.IKRigDefinition, unreal.IKRigDefinitionFactory())
    controller = unreal.IKRigController.get_controller(rig)
    controller.set_skeletal_mesh(mesh)
    if not controller.apply_auto_generated_retarget_definition():
        raise RuntimeError("Unreal didn't recognise the Mixamo skeleton, so it couldn't set up the IK rig")
    # Unreal splits Mixamo's legs at the ankle, the MetaHuman's run hip to ball of the foot - make them match
    for side in ("Left", "Right"):
        controller.set_retarget_chain_end_bone(f"{side}Leg", f"{side}ToeBase")
        controller.remove_retarget_chain(f"{side}Foot")
    unreal.EditorAssetLibrary.save_loaded_asset(rig)
    return rig


# Mixamo chain -> MetaHuman chain. Done by hand: Unreal's guessing put the MetaHuman's root on Mixamo's
# right foot and some fingers on the legs. Fingers are left out on purpose - the Mutant only has three on
# one hand, and the MetaHuman's own relaxed hand looks better than a claw.
CHAIN_MAP = {"Spine": "Spine", "Neck": "Neck", "Head": "Head",
             "LeftClavicle": "LeftClavicle", "LeftArm": "LeftArm", "RightClavicle": "RightClavicle",
             "RightArm": "RightArm", "LeftLeg": "LeftLeg", "RightLeg": "RightLeg"}


def _retargeter(source_rig, source_mesh, target_mesh):
    target_rig = unreal.load_asset("/MetaHumanCharacter/Animation/Retargeting/IK_MH_IKRig")
    path = f"{MIXAMO}/RTG_Mixamo_To_MetaHuman"
    # made fresh each time, so a change here always takes
    if unreal.EditorAssetLibrary.does_asset_exist(path):
        unreal.EditorAssetLibrary.delete_asset(path)
    retargeter = _asset(path, unreal.IKRetargeter, unreal.IKRetargetFactory())
    controller = unreal.IKRetargeterController.get_controller(retargeter)
    source, target = unreal.RetargetSourceOrTarget.SOURCE, unreal.RetargetSourceOrTarget.TARGET
    controller.set_ik_rig(source, source_rig)
    controller.set_ik_rig(target, target_rig)
    controller.set_preview_mesh(source, source_mesh)
    controller.set_preview_mesh(target, target_mesh)
    controller.add_default_ops()
    # no root motion: Mixamo has no root bone, so that op builds one out of the hips - tilt and all - and the
    # fight pins the root anyway, which left the body leaning and shoved sideways
    for index in reversed(range(controller.get_num_retarget_ops())):
        if "root" in str(controller.get_op_name(index)).lower():
            controller.remove_retarget_op(index)
    controller.assign_ik_rig_to_all_ops(source, source_rig)
    controller.assign_ik_rig_to_all_ops(target, target_rig)
    controller.auto_map_chains(unreal.AutoMapChainType.CLEAR, True)
    for index in range(controller.get_num_retarget_ops()):
        op = controller.get_op_name(index)
        try:
            controller.get_chain_map(op)
        except Exception:
            continue
        for source_chain, target_chain in CHAIN_MAP.items():
            controller.set_source_chain(source_chain, target_chain, op)
        log(f"chains for {op}: {controller.get_chain_map(op)}")
    # Mixamo stands in a T-pose and the MetaHuman in an A-pose - line the arms up so they don't come out wrong
    controller.auto_align_all_bones(source)
    log("retargeter ops: " + ", ".join(str(controller.get_op_name(i)) for i in range(controller.get_num_retarget_ops())))
    unreal.EditorAssetLibrary.save_loaded_asset(retargeter)
    return retargeter


# clips where the fight itself does the going up - the clip mustn't add its own height on top
AIRBORNE = ("jump", "air_", "hop_back", "firebrick_flight", "firing_line", "fall", "sweep_fall", "thrown", "land")


def _soft(value, limit):
    # squashes anything past the limit smoothly instead of cutting it off
    return limit * math.tanh(value / limit)


def _in_place(sequence, standing_height):
    # The fight moves the fighters; the clip only poses them. Mixamo clips walk, run and leap about, so pull
    # the pelvis back over the feet: sideways and forward travel is squashed to a few cm, and in clips
    # where the fight does the jumping, so is any rise above standing height. Going down (crouching,
    # lying on the floor) is left alone.
    library = unreal.AnimationLibrary
    poses = [library.get_bone_pose_for_frame(sequence, "pelvis", frame, False)
             for frame in range(library.get_num_frames(sequence) + 1)]
    positions = [pose.translation for pose in poses]
    if not positions:
        return
    airborne = str(sequence.get_name()).startswith(AIRBORNE)
    start = positions[0]
    fixed = []
    for p in positions:
        x = start.x + _soft(p.x - start.x, 6.0)
        y = start.y + _soft(p.y - start.y, 12.0)
        z = p.z
        if airborne and z > standing_height:
            z = standing_height + _soft(z - standing_height, 8.0)
        fixed.append(unreal.Vector3f(x, y, z))
    rotations = [unreal.Quat4f(pose.rotation.x, pose.rotation.y, pose.rotation.z, pose.rotation.w) for pose in poses]
    scales = [unreal.Vector3f(pose.scale3d.x, pose.scale3d.y, pose.scale3d.z) for pose in poses]
    sequence.controller.set_bone_track_keys("pelvis", fixed, rotations, scales, True)


def animations():
    _not_playing()
    folder = _fbx_folder()
    clips = sorted(f for f in os.listdir(folder) if f.endswith(".fbx") and not f.startswith("_"))
    log(f"animations: {len(clips)} clips in {folder}")

    # the Mixamo character itself, for its skeleton (Fighting Idle was downloaded with the skin on)
    mesh_path = f"{MIXAMO}/SK_Mixamo"
    if not unreal.EditorAssetLibrary.does_asset_exist(mesh_path):
        _import([os.path.join(folder, "_skeleton.fbx")], MIXAMO)
        unreal.EditorAssetLibrary.rename_asset(f"{MIXAMO}/_skeleton", mesh_path)
    mesh = unreal.load_asset(mesh_path)
    if not isinstance(mesh, unreal.SkeletalMesh):
        raise RuntimeError(f"{mesh_path} isn't a skeletal mesh: {mesh}")
    imported = _import([os.path.join(folder, c) for c in clips], f"{MIXAMO}/Clips", mesh.skeleton)
    log(f"animations: imported {len(imported)} clips")

    target_mesh = unreal.load_asset("/Game/MetaHumans/Temper/Body/SKM_Temper_BodyMesh")
    retargeter = _retargeter(_mixamo_rig(mesh), mesh, target_mesh)

    registry = unreal.AssetRegistryHelpers.get_asset_registry()
    sources = [a for a in registry.get_assets_by_path(f"{MIXAMO}/Clips", recursive=False)
               if a.asset_class_path.asset_name == "AnimSequence"]
    unreal.EditorAssetLibrary.delete_directory(ANIMATIONS)
    made = unreal.IKRetargetBatchOperation.duplicate_and_retarget(
        sources, mesh, target_mesh, retargeter, "", "", "", "", ANIMATIONS, False, False, True)
    log(f"animations: retargeted {len(made)} onto the MetaHuman skeleton")

    # the fight looks clips up by name, with "-" or "_" both fine
    stand = unreal.load_asset(f"{ANIMATIONS}/stand")
    standing_height = unreal.AnimationLibrary.get_bone_pose_for_frame(stand, "pelvis", 0, False).translation.z
    log(f"animations: standing pelvis height {standing_height:.1f} cm")
    for asset in registry.get_assets_by_path(ANIMATIONS, recursive=False):
        sequence = unreal.load_asset(str(asset.package_name))
        if isinstance(sequence, unreal.AnimSequence):
            try:
                _in_place(sequence, standing_height)
            except Exception as error:
                log(f"  {sequence.get_name()}: couldn't take the travel out - {error}")
            # the fight moves the fighters itself, so a clip mustn't carry them off somewhere else
            sequence.set_editor_property("enable_root_motion", False)
            sequence.set_editor_property("force_root_lock", True)
    unreal.EditorAssetLibrary.save_directory(ANIMATIONS, only_if_is_dirty=False, recursive=True)

    for name, fighter in FIGHTERS.items():
        look = unreal.load_asset(f"/Game/Fighters/{fighter['id']}/Look")
        if look is None:
            continue
        picks = look.get_editor_property("animations")
        # the MetaHuman idle was only standing in until now
        if "stand" in picks:
            picks.pop("stand")
        chosen = dict(KILN_PICKS) if fighter["id"] == "kiln" else {}
        # MetaHuman's walk is a relaxed stroll with the arms down, which flicks in and out of the guard every
        # step - until there are boxing steps in Saved/MixamoFBX, moving keeps the fighter's own guard
        for walk in ("walk-forward", "walk-back", "run"):
            if not unreal.EditorAssetLibrary.does_asset_exist(f"{ANIMATIONS}/{walk.replace('-', '_')}"):
                chosen[walk] = chosen.get("stand", "stand")
            elif walk in picks:
                picks.pop(walk)
        for fight_name, clip in chosen.items():
            sequence = unreal.load_asset(f"{ANIMATIONS}/{clip.replace('-', '_')}")
            if sequence is not None:
                picks[fight_name] = sequence
        look.set_editor_property("animations", picks)
        look.set_editor_property("animation_folder", unreal.DirectoryPath(path=ANIMATIONS))
        unreal.EditorAssetLibrary.save_loaded_asset(look)
        log(f"{name}: {len(picks)} picked clips, the rest from {ANIMATIONS}")


def play():
    # starts a fight in the editor, to see the fighters in it
    _not_playing()
    unreal.EditorAssetLibrary.save_directory("/Game/Fighters", only_if_is_dirty=True, recursive=True)
    unreal.get_editor_subsystem(unreal.LevelEditorSubsystem).editor_request_begin_play()
    log("fight started")

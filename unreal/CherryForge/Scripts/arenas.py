# Builds the arenas as Unreal levels. Run in the editor through a script request (see
# Content/Python/init_unreal.py) - "arenas:forge_floor".
#
# Everything is made from Unreal's basic shapes and one surface material, so the level can be rebuilt
# from scratch any time: the script clears out what it made last time and starts again.
#
# Layout (Unreal axes): the camera sits back along -X looking down +X, the fighters move along Y,
# Z is up. The fight's walls are at Y = +-780 cm, so the back of the stage from X = 400 on is free.

import unreal

from fighters import log, _not_playing

ARENAS = "/Game/Arenas"
SURFACE = f"{ARENAS}/Materials/M_CF_Surface"
SHAPES = "/Engine/BasicShapes"
TAG = "cf_arena"

# the knobs for the look - exposure is camera stops (0 is a lit interior, + brighter), lights in candela
EXPOSURE = 5.5
LIGHT_SCALE = 1.0
FOG_DENSITY = 0.03
FOG_SCATTER = 1.0


# ---------------------------------------------------------------- materials

def _surface_material():
    # one material for everything: colour, metal, roughness and glow are parameters, and a bit of
    # world-space noise breaks up flat colours so big surfaces don't look like plastic
    if unreal.EditorAssetLibrary.does_asset_exist(SURFACE):
        return unreal.load_asset(SURFACE)
    lib = unreal.MaterialEditingLibrary
    folder, name = SURFACE.rsplit("/", 1)
    material = unreal.AssetToolsHelpers.get_asset_tools().create_asset(
        name, folder, unreal.Material, unreal.MaterialFactoryNew())

    def node(cls, x, y):
        return lib.create_material_expression(material, cls, x, y)

    color = node(unreal.MaterialExpressionVectorParameter, -800, -200)
    color.set_editor_property("parameter_name", "Color")
    color.set_editor_property("default_value", unreal.LinearColor(0.2, 0.2, 0.2, 1))

    grime = node(unreal.MaterialExpressionScalarParameter, -800, -40)
    grime.set_editor_property("parameter_name", "Grime")
    grime.set_editor_property("default_value", 0.35)

    scale = node(unreal.MaterialExpressionScalarParameter, -1100, 80)
    scale.set_editor_property("parameter_name", "GrimeScale")
    scale.set_editor_property("default_value", 0.004)

    position = node(unreal.MaterialExpressionWorldPosition, -1100, 200)
    scaled = node(unreal.MaterialExpressionMultiply, -900, 160)
    lib.connect_material_expressions(position, "", scaled, "A")
    lib.connect_material_expressions(scale, "", scaled, "B")
    noise = node(unreal.MaterialExpressionNoise, -700, 160)
    noise.set_editor_property("output_min", 0.0)
    noise.set_editor_property("output_max", 1.0)
    noise.set_editor_property("levels", 4)
    lib.connect_material_expressions(scaled, "", noise, "Position")

    # colour * lerp(1, noise, grime)
    one = node(unreal.MaterialExpressionConstant, -600, 60)
    one.set_editor_property("r", 1.0)
    mix = node(unreal.MaterialExpressionLinearInterpolate, -450, 80)
    lib.connect_material_expressions(one, "", mix, "A")
    lib.connect_material_expressions(noise, "", mix, "B")
    lib.connect_material_expressions(grime, "", mix, "Alpha")
    tinted = node(unreal.MaterialExpressionMultiply, -250, -120)
    lib.connect_material_expressions(color, "", tinted, "A")
    lib.connect_material_expressions(mix, "", tinted, "B")
    lib.connect_material_property(tinted, "", unreal.MaterialProperty.MP_BASE_COLOR)

    metal = node(unreal.MaterialExpressionScalarParameter, -400, 300)
    metal.set_editor_property("parameter_name", "Metallic")
    lib.connect_material_property(metal, "", unreal.MaterialProperty.MP_METALLIC)

    rough = node(unreal.MaterialExpressionScalarParameter, -400, 400)
    rough.set_editor_property("parameter_name", "Roughness")
    rough.set_editor_property("default_value", 0.7)
    # rougher where it's grimier
    rough_mix = node(unreal.MaterialExpressionLinearInterpolate, -200, 420)
    lib.connect_material_expressions(rough, "", rough_mix, "A")
    lib.connect_material_expressions(one, "", rough_mix, "B")
    lib.connect_material_expressions(noise, "", rough_mix, "Alpha")
    lib.connect_material_property(rough_mix, "", unreal.MaterialProperty.MP_ROUGHNESS)

    glow = node(unreal.MaterialExpressionVectorParameter, -400, 520)
    glow.set_editor_property("parameter_name", "Glow")
    glow.set_editor_property("default_value", unreal.LinearColor(0, 0, 0, 1))
    strength = node(unreal.MaterialExpressionScalarParameter, -400, 680)
    strength.set_editor_property("parameter_name", "GlowStrength")
    strength.set_editor_property("default_value", 0.0)
    emissive = node(unreal.MaterialExpressionMultiply, -200, 580)
    lib.connect_material_expressions(glow, "", emissive, "A")
    lib.connect_material_expressions(strength, "", emissive, "B")
    lib.connect_material_property(emissive, "", unreal.MaterialProperty.MP_EMISSIVE_COLOR)

    lib.recompile_material(material)
    unreal.EditorAssetLibrary.save_loaded_asset(material)
    return material


# name: (colour, metallic, roughness, grime, glow colour, glow strength)
LOOKS = {
    "floor":      ((0.07, 0.065, 0.06), 0.3, 0.6, 0.55, None, 0),
    "plate":      ((0.11, 0.1, 0.09), 0.45, 0.45, 0.45, None, 0),
    "wall":       ((0.05, 0.035, 0.03), 0.0, 0.9, 0.6, None, 0),
    "brick":      ((0.09, 0.04, 0.025), 0.0, 0.85, 0.7, None, 0),
    "steel":      ((0.12, 0.11, 0.1), 0.95, 0.35, 0.4, None, 0),
    "rust":       ((0.18, 0.07, 0.03), 0.6, 0.7, 0.6, None, 0),
    "hazard":     ((0.35, 0.22, 0.02), 0.3, 0.6, 0.5, None, 0),
    "molten":     ((0.3, 0.08, 0.01), 0.0, 0.3, 0.3, (1.0, 0.32, 0.04), 30),
    "furnace":    ((0.3, 0.1, 0.02), 0.0, 0.3, 0.6, (1.0, 0.33, 0.05), 6),
    "ember":      ((0.2, 0.05, 0.01), 0.0, 0.5, 0.4, (1.0, 0.25, 0.03), 8),
    "lamp":       ((0.3, 0.3, 0.3), 0.0, 0.3, 0.0, (1.0, 0.8, 0.55), 20),
}


def _materials():
    base = _surface_material()
    made = {}
    for name, (color, metallic, rough, grime, glow, strength) in LOOKS.items():
        path = f"{ARENAS}/Materials/MI_CF_{name.capitalize()}"
        if unreal.EditorAssetLibrary.does_asset_exist(path):
            unreal.EditorAssetLibrary.delete_asset(path)
        factory = unreal.MaterialInstanceConstantFactoryNew()
        instance = unreal.AssetToolsHelpers.get_asset_tools().create_asset(
            path.rsplit("/", 1)[1], path.rsplit("/", 1)[0], unreal.MaterialInstanceConstant, factory)
        lib = unreal.MaterialEditingLibrary
        instance.set_editor_property("parent", base)
        lib.set_material_instance_vector_parameter_value(instance, "Color", unreal.LinearColor(*color, 1))
        lib.set_material_instance_scalar_parameter_value(instance, "Metallic", metallic)
        lib.set_material_instance_scalar_parameter_value(instance, "Roughness", rough)
        lib.set_material_instance_scalar_parameter_value(instance, "Grime", grime)
        if glow:
            lib.set_material_instance_vector_parameter_value(instance, "Glow", unreal.LinearColor(*glow, 1))
            lib.set_material_instance_scalar_parameter_value(instance, "GlowStrength", strength)
        lib.update_material_instance(instance)
        unreal.EditorAssetLibrary.save_loaded_asset(instance)
        made[name] = instance
    return made


# ---------------------------------------------------------------- building

def _rotator(r):
    # written (pitch, yaw, roll) here; Unreal's Python Rotator takes roll first, so name them
    return unreal.Rotator(pitch=r[0], yaw=r[1], roll=r[2])


class _Builder:
    def __init__(self, materials):
        self.actors = unreal.get_editor_subsystem(unreal.EditorActorSubsystem)
        self.materials = materials
        self.meshes = {shape: unreal.load_asset(f"{SHAPES}/{shape}") for shape in ("Cube", "Cylinder", "Plane", "Sphere", "Cone")}
        self.count = 0

    def _tag(self, actor, label, folder):
        actor.set_actor_label(label)
        actor.tags = [TAG]
        actor.set_folder_path(f"Arena/{folder}")

    def block(self, label, shape, look, location, size, rotation=(0, 0, 0), folder="Set", shadows=True):
        # size in cm - the basic shapes are 100 cm across
        actor = self.actors.spawn_actor_from_class(unreal.StaticMeshActor, unreal.Vector(*location),
                                                   _rotator(rotation))
        mesh = actor.static_mesh_component
        mesh.set_static_mesh(self.meshes[shape])
        mesh.set_material(0, self.materials[look])
        mesh.set_cast_shadow(shadows)
        actor.set_actor_scale3d(unreal.Vector(size[0] / 100.0, size[1] / 100.0, size[2] / 100.0))
        self._tag(actor, label, folder)
        self.count += 1
        return actor

    def point_light(self, label, location, color, intensity, radius, shadows=False, folder="Lights"):
        actor = self.actors.spawn_actor_from_class(unreal.PointLight, unreal.Vector(*location))
        light = actor.point_light_component
        light.set_light_color(unreal.LinearColor(*color, 1))
        _set(light, "intensity_units", unreal.LightUnits.CANDELAS)
        light.set_intensity(intensity * LIGHT_SCALE)
        light.set_attenuation_radius(radius)
        light.set_cast_shadows(shadows)
        _set(light, "volumetric_scattering_intensity", FOG_SCATTER)
        self._tag(actor, label, folder)
        return actor

    def spot_light(self, label, location, rotation, color, intensity, radius, cone, shadows=True, folder="Lights"):
        actor = self.actors.spawn_actor_from_class(unreal.SpotLight, unreal.Vector(*location), _rotator(rotation))
        light = actor.spot_light_component
        light.set_light_color(unreal.LinearColor(*color, 1))
        _set(light, "intensity_units", unreal.LightUnits.CANDELAS)
        light.set_intensity(intensity * LIGHT_SCALE)
        light.set_attenuation_radius(radius)
        _set(light, "volumetric_scattering_intensity", FOG_SCATTER)
        light.set_outer_cone_angle(cone)
        light.set_inner_cone_angle(cone * 0.6)
        light.set_cast_shadows(shadows)
        self._tag(actor, label, folder)
        return actor

    def spawn(self, cls, label, location=(0, 0, 0), rotation=(0, 0, 0), folder="Atmosphere"):
        actor = self.actors.spawn_actor_from_class(cls, unreal.Vector(*location), _rotator(rotation))
        self._tag(actor, label, folder)
        return actor


def _set(target, names, value):
    # property names move about between engine versions - try each spelling, and say if none took
    for name in names if isinstance(names, tuple) else (names,):
        try:
            target.set_editor_property(name, value)
            return True
        except Exception:
            continue
    log(f"  couldn't set {names} on {target.get_class().get_name()}")
    return False


def _clear():
    actors = unreal.get_editor_subsystem(unreal.EditorActorSubsystem)
    for actor in actors.get_all_level_actors():
        if TAG in [str(t) for t in actor.tags]:
            actors.destroy_actor(actor)


def _level(path):
    levels = unreal.get_editor_subsystem(unreal.LevelEditorSubsystem)
    if unreal.EditorAssetLibrary.does_asset_exist(path):
        levels.load_level(path)
    else:
        levels.new_level(path)


def _forge_set(b):
    # --- the floor: steel plates the fighters stand on, darker floor beyond
    b.block("Floor", "Cube", "floor", (800, 0, -50), (6000, 7000, 100), folder="Floor")
    for i, y in enumerate(range(-900, 901, 300)):
        b.block(f"FloorPlate{i}", "Cube", "plate", (0, y, -49), (500, 296, 100), folder="Floor")
    # hazard stripe along the front edge of the molten channel
    b.block("HazardStrip", "Cube", "hazard", (960, 0, -48), (40, 6000, 100), folder="Floor")

    # --- the molten channel running across the back of the stage, with its glow
    b.block("ChannelLeft", "Cube", "steel", (1020, 0, 10), (20, 6000, 40), folder="Channel")
    b.block("Molten", "Cube", "molten", (1080, 0, -35), (100, 6000, 100), folder="Channel", shadows=False)
    b.block("ChannelRight", "Cube", "steel", (1140, 0, 10), (20, 6000, 40), folder="Channel")
    for i, y in enumerate(range(-2400, 2401, 600)):
        b.point_light(f"ChannelGlow{i}", (1080, y, 60), (1.0, 0.35, 0.08), 1400, 1000)

    # --- back wall: brick with steel ribs
    b.block("BackWall", "Cube", "brick", (2700, 0, 800), (100, 7000, 1800), folder="Walls")
    for i, y in enumerate(range(-3000, 3001, 750)):
        b.block(f"WallRib{i}", "Cube", "steel", (2630, y, 800), (60, 80, 1800), folder="Walls")

    for i, y in enumerate((-2200, -1050, 1050, 2200)):
        b.spot_light(f"WallWash{i}", (1600, y, 50), (70, 0, 0), (1.0, 0.4, 0.12), 2500, 2500, 60, shadows=False)

    # --- the furnace: a big brick block with a white-hot mouth, the centrepiece behind the fight
    b.block("FurnaceBody", "Cube", "brick", (2000, 0, 450), (900, 1300, 900), folder="Furnace")
    b.block("FurnaceHood", "Cube", "rust", (1900, 0, 980), (1000, 1500, 160), folder="Furnace")
    b.block("FurnaceStack", "Cylinder", "rust", (2150, 0, 1700), (380, 380, 1400), folder="Furnace")
    b.block("FurnaceMouthFrame", "Cube", "steel", (1545, 0, 300), (20, 620, 440), folder="Furnace")
    b.block("FurnaceMouth", "Cube", "furnace", (1528, 0, 280), (10, 440, 260), folder="Furnace", shadows=False)
    # a heavy grate across the mouth, so it reads as a furnace door and not a window
    for i, y in enumerate(range(-180, 181, 60)):
        b.block(f"Grate{i}", "Cube", "steel", (1515, y, 280), (14, 16, 270), folder="Furnace")
    b.block("GrateBar", "Cube", "steel", (1514, 0, 300), (14, 460, 18), folder="Furnace")
    b.block("FurnaceLip", "Cube", "steel", (1500, 0, 120), (120, 700, 30), folder="Furnace")
    # the furnace light sits just inside the mouth, so it throws its glow out across the floor and the
    # fighters' backs rather than lighting up the furnace's own front
    b.spot_light("FurnaceLight", (1520, 0, 320), (-12, 180, 0), (1.0, 0.45, 0.12), 6000, 3500, 70)
    b.point_light("FurnaceSpill", (1470, 0, 160), (1.0, 0.4, 0.1), 300, 500)

    # a crucible hanging off the gantry, tipped towards the channel
    b.block("Crucible", "Cylinder", "rust", (1300, -1500, 520), (260, 260, 280), rotation=(0, 0, 18), folder="Furnace")
    b.block("CrucibleGlow", "Cylinder", "molten", (1300, -1500, 655), (220, 220, 10), rotation=(0, 0, 18), folder="Furnace", shadows=False)
    b.point_light("CrucibleLight", (1300, -1500, 750), (1.0, 0.4, 0.08), 1800, 1000)

    # --- pillars and the overhead gantry
    for i, y in enumerate((-2400, -1200, 1200, 2400)):
        b.block(f"Pillar{i}", "Cube", "steel", (1250, y, 600), (120, 120, 1200), folder="Gantry")
        b.block(f"PillarFoot{i}", "Cube", "rust", (1250, y, 25), (200, 200, 50), folder="Gantry")
    b.block("GantryBeam", "Cube", "rust", (1250, 0, 1150), (90, 5600, 110), folder="Gantry")
    b.block("GantryBeamFront", "Cube", "steel", (500, 0, 1300), (60, 5600, 80), folder="Gantry")
    for i, y in enumerate((-1500, -200, 900)):
        b.block(f"Chain{i}", "Cylinder", "steel", (1250, y, 900), (8, 8, 500), folder="Gantry")

    # hanging work lamps over the play area
    for i, y in enumerate((-500, 500)):
        b.block(f"Lamp{i}", "Cone", "steel", (350, y, 900), (90, 90, 60), rotation=(0, 0, 180), folder="Gantry")
        b.block(f"LampBulb{i}", "Sphere", "lamp", (350, y, 868), (30, 30, 30), folder="Gantry", shadows=False)
        b.spot_light(f"LampLight{i}", (350, y, 860), (-90, 0, 0), (1.0, 0.82, 0.6), 1500, 1600, 42)

    # --- clutter: barrels, an anvil, crates - towards the sides and the back, out of the fight
    for i, (x, y) in enumerate(((700, -1600), (800, -1750), (650, 1700), (760, 1850), (1700, 1500))):
        b.block(f"Barrel{i}", "Cylinder", "rust", (x, y, 55), (90, 90, 110), folder="Props")
    b.block("AnvilBase", "Cube", "steel", (600, 1250, 30), (80, 60, 60), folder="Props")
    b.block("AnvilTop", "Cube", "steel", (600, 1250, 85), (140, 55, 40), folder="Props")
    for i, (x, y, z, s) in enumerate(((900, 2200, 60, 120), (950, 2250, 180, 110), (800, -2300, 50, 100))):
        b.block(f"Crate{i}", "Cube", "wall", (x, y, z), (s, s, s), rotation=(0, 8 * i, 0), folder="Props")
    # glowing slag lumps by the channel
    for i, (x, y) in enumerate(((990, -700), (1000, 600), (980, 1900))):
        b.block(f"Slag{i}", "Sphere", "ember", (x, y, 8), (60, 45, 30), folder="Props", shadows=False)


def _atmosphere(b):
    fog = b.spawn(unreal.ExponentialHeightFog, "Fog")
    f = fog.component
    _set(f, "fog_density", FOG_DENSITY)
    _set(f, "fog_height_falloff", 0.25)
    _set(f, ("fog_inscattering_luminance", "fog_inscattering_color"), unreal.LinearColor(0.09, 0.035, 0.012, 1))
    _set(f, ("enable_volumetric_fog", "volumetric_fog", "b_enable_volumetric_fog"), True)
    _set(f, "volumetric_fog_scattering_distribution", 0.4)
    _set(f, "volumetric_fog_albedo", unreal.Color(255, 220, 190, 255))

    sky = b.spawn(unreal.SkyLight, "Ambient")
    s = sky.light_component
    _set(s, "source_type", unreal.SkyLightSourceType.SLS_CAPTURED_SCENE)
    s.set_mobility(unreal.ComponentMobility.MOVABLE)
    s.set_intensity(0.25)
    s.set_light_color(unreal.LinearColor(0.5, 0.45, 0.42, 1))
    _set(s, "lower_hemisphere_color", unreal.LinearColor(0.02, 0.015, 0.012, 1))

    # key light on the fighters: warm, high and straight in front so both faces catch it
    b.spot_light("KeyLight", (-700, 0, 600), (-36, 0, 0), (1.0, 0.78, 0.6), 12000, 3000, 45)
    # cool rim from behind-right, so the fighters stand out from the orange background
    b.spot_light("RimLight", (900, 1300, 700), (-20, -125, 0), (0.55, 0.65, 1.0), 4000, 2800, 35)
    # soft fill from the camera side
    b.point_light("Fill", (-700, 0, 250), (0.8, 0.75, 0.7), 800, 1800)

    post = b.spawn(unreal.PostProcessVolume, "Post")
    post.set_editor_property("unbound", True)
    settings = post.settings
    for name, value in (
            ("override_auto_exposure_method", True), ("auto_exposure_method", unreal.AutoExposureMethod.AEM_MANUAL),
            ("override_auto_exposure_bias", True), ("auto_exposure_bias", EXPOSURE),
            ("override_bloom_intensity", True), ("bloom_intensity", 1.2),
            ("override_vignette_intensity", True), ("vignette_intensity", 0.55),
            ("override_film_grain_intensity", True), ("film_grain_intensity", 0.12),
            ("override_color_saturation", True), ("color_saturation", unreal.Vector4(1.0, 0.95, 0.9, 1.0)),
            ("override_color_contrast", True), ("color_contrast", unreal.Vector4(1.1, 1.1, 1.1, 1.0)),
            ("override_scene_color_tint", True), ("scene_color_tint", unreal.LinearColor(1.0, 0.93, 0.85, 1)),
    ):
        try:
            settings.set_editor_property(name, value)
        except Exception as error:
            log(f"  post {name}: {error}")
    post.set_editor_property("settings", settings)


def forge_floor():
    _not_playing()
    path = f"{ARENAS}/ForgeFloor"
    _level(path)
    _clear()
    b = _Builder(_materials())
    _forge_set(b)
    _atmosphere(b)

    # the fight itself - the level brings its own floor and lights, so no placeholder stage
    director = b.spawn(unreal.CFFightDirector, "FightDirector", folder="Fight")
    director.set_editor_property("arena", "forge-floor")
    director.set_editor_property("build_placeholder_stage", False)

    unreal.get_editor_subsystem(unreal.LevelEditorSubsystem).save_current_level()
    log(f"Forge Floor: {b.count} pieces, saved as {path}")


def stop():
    # ends a fight that's running in the editor
    unreal.get_editor_subsystem(unreal.LevelEditorSubsystem).editor_request_end_play()


def shot():
    # a screenshot of the running fight, into Saved/Screenshots/WindowsEditor
    world = unreal.get_editor_subsystem(unreal.UnrealEditorSubsystem).get_game_world()
    if world:
        unreal.SystemLibrary.execute_console_command(world, "HighResShot 1600x900")

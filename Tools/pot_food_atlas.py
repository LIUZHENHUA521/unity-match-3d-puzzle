"""Lift baked shadows in the purchased food atlases during source import."""
from io import BytesIO

import numpy as np
from PIL import Image, ImageDraw, ImageFilter


def model_coverage(model, size):
    width, height = size
    mask = Image.new('L', size)
    draw = ImageDraw.Draw(mask)
    underside = np.zeros((height, width), dtype=np.float32)
    uv = np.array([(point['x'] * width, (1 - point['y']) * height) for point in model['uv']])
    down = -np.array([normal['y'] for normal in model['normals']])
    for indices in np.asarray(model['triangles']).reshape(-1, 3):
        triangle = uv[indices]
        draw.polygon([tuple(point) for point in triangle], fill=255)
        if max(down[indices]) <= 0:
            continue

        # Interpolate the model-space normal across the UV triangle, keeping
        # the lift continuous across curved surfaces and locked to the item.
        origin, second, third = triangle
        edge_a, edge_b = second - origin, third - origin
        determinant = edge_a[0] * edge_b[1] - edge_a[1] * edge_b[0]
        if abs(determinant) < 1e-6:
            continue
        x0, y0 = np.maximum(0, np.floor(triangle.min(axis=0)).astype(int))
        x1, y1 = np.minimum(size, np.ceil(triangle.max(axis=0)).astype(int))
        if x0 >= x1 or y0 >= y1:
            continue
        y, x = np.ogrid[y0:y1, x0:x1]
        x, y = x + .5 - origin[0], y + .5 - origin[1]
        a = (x * edge_b[1] - y * edge_b[0]) / determinant
        b = (edge_a[0] * y - edge_a[1] * x) / determinant
        c = 1 - a - b
        downward = c * down[indices[0]] + a * down[indices[1]] + b * down[indices[2]]
        weight = np.clip(downward, 0, 1) * ((a >= 0) & (b >= 0) & (c >= 0))
        region = underside[y0:y1, x0:x1]
        np.maximum(region, weight, out=region)
    # Include the UV gutter for bilinear filtering and mip generation.
    underside = Image.fromarray(np.rint(underside * 255).astype(np.uint8))
    underside = underside.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(1))
    return np.asarray(mask.filter(ImageFilter.MaxFilter(5))) != 0, np.asarray(underside) / 255


def brighten_atlas(source, models, pack):
    image = Image.open(BytesIO(source)).convert('RGBA')
    pixels = np.array(image)
    rgb = pixels[:, :, :3].astype(np.float32)
    value = rgb.max(axis=2)
    strength = np.zeros(value.shape, dtype=np.float32)
    paper = np.zeros_like(strength)
    underside_lift = np.zeros_like(strength)
    eggplant_mask = None
    ham_slice_mask = None
    prosciutto_mask = None
    provolone_underside = None
    tuna_mask = None
    fig_underside = None
    kiwi_mask = None
    passion_underside = None
    macaron_mask = None
    swiss_roll_mask = None
    avocado_mask = None
    for model in models:
        mask, underside = model_coverage(model, image.size)
        if pack == 'vegetable' and model['name'] == 'Eggplant':
            eggplant_mask = mask
        if pack == 'meat' and model['name'] == 'HamSlices':
            ham_slice_mask = mask
        if pack == 'meat' and model['name'] == 'Prosciutto':
            prosciutto_mask = mask
        if pack == 'meat' and model['name'] == 'Provolone':
            provolone_underside = np.where(mask, np.clip((underside - .6) / .35, 0, 1), 0)
        if pack == 'grocery' and model['name'] == 'TunaCan':
            tuna_mask = mask
        if pack == 'fruit' and model['name'] == 'Fig':
            fig_underside = np.where(mask, np.clip((underside - .43) / .45, 0, 1), 0)
        if pack == 'fruit' and model['name'] == 'KiwiHalf':
            kiwi_mask = mask
        if pack == 'fruit' and model['name'] == 'PassionFruitHalf':
            passion_underside = np.where(mask, np.clip((underside - .57) / .32, 0, 1), 0)
        if pack == 'sweets' and model['name'] == 'Macarons':
            macaron_mask = mask
        if pack == 'sweets' and model['name'] == 'SwissRoll':
            swiss_roll_mask = mask
        if pack == 'fruit' and model['name'] == 'AvocadoHalf':
            avocado_mask = mask
        # A dark ingredient should still look darker than a white package.
        reference = max(1, np.percentile(value[mask], 85))
        shadow = np.clip(1 - (value[mask] / reference) ** 2, 0, 1)
        if pack == 'grocery' and model['name'] == 'RiceBag':
            # The back panel wraps around the UV seam in this 1024px atlas.
            y, x = np.mgrid[:image.height, :image.width]
            luma = rgb @ np.array([.2126, .7152, .0722], dtype=np.float32)
            paper = (mask * np.clip((abs(x - 690) - 87) / 25, 0, 1)
                     * np.clip((y - 435) / 20, 0, 1) * np.clip((629 - y) / 20, 0, 1)
                     * np.clip((luma - 28) / 49, 0, 1)
                     * np.clip((rgb[:, :, 0] - rgb[:, :, 1] + 1) / 5, 0, 1))
        else:
            strength[mask] = np.maximum(strength[mask], shadow)
        underside_lift[mask] = np.maximum(underside_lift[mask], underside[mask] * shadow)
    # Keep hue in saturated shadows. Fade the adjustment near black to retain ink.
    fill = .32 if pack == 'grocery' else .24
    lift = fill * strength * np.clip(value / 55, 0, 1) * (255 - value)
    tint = (rgb + 18) / (value[:, :, None] + 18)
    corrected = rgb + lift[:, :, None] * tint
    # Neutral fill for the rice label, slightly brighter than the first .36 proof.
    corrected = np.maximum(corrected, rgb + (.48 * paper[:, :, None]) * (255 - rgb))
    # Counter the baked overhead light. Scale RGB together to preserve hue,
    # cap the gain at the texture range and protect the darkest printed detail.
    peak = corrected.max(axis=2)
    gain = np.minimum(.75 * underside_lift * np.clip(value / 55, 0, 1),
                      255 / np.maximum(peak, 1) - 1)
    corrected *= 1 + gain[:, :, None]
    if eggplant_mask is not None:
        # The purple skin also has baked shading along the sides. Fade the
        # correction into the lighter skin and exclude the green calyx.
        skin = corrected[eggplant_mask]
        red, green, blue = skin.T
        purple = np.clip((np.minimum(red, blue) - green) / 25, 0, 1)
        peak = skin.max(axis=1)
        lift = .5 * purple * np.maximum(128 - peak, 0)
        corrected[eggplant_mask] = skin * (1 + lift / np.maximum(peak, 1))[:, None]
    if ham_slice_mask is not None:
        # Compress the baked color variation on the slice. Relative redness
        # distinguishes the pink meat from the pale fat even in shadow.
        ham = corrected[ham_slice_mask]
        red, green, _ = ham.T
        meat = np.clip(((red - green) / np.maximum(red, 1) - .14) / .18, 0, 1)
        fat_tone = np.array([246, 226, 218], dtype=np.float32)
        meat_tone = np.array([243, 152, 168], dtype=np.float32)
        target = fat_tone + meat[:, None] * (meat_tone - fat_tone)
        corrected[ham_slice_mask] = ham + .72 * (target - ham)
    if prosciutto_mask is not None:
        # Lift the baked brown patches on the golden rind, preserving the red
        # cut, white binding and dark tip.
        rind = corrected[prosciutto_mask]
        red, green, blue = rind.T
        gold = np.clip((green - .48 * red) / 25, 0, 1)
        gold *= np.clip((green - blue - 14) / 28, 0, 1)
        brightness = .5 * (red + green)
        gain = .55 * gold * np.maximum(191 - brightness, 0) / np.maximum(brightness, 1)
        corrected[prosciutto_mask] = rind * (1 + gain[:, None])
    if provolone_underside is not None:
        # Raise the warm brown center toward the golden rim, fading out along
        # the underside slope. Only lift channels below the base tone.
        base_tone = np.array([221, 161, 61], dtype=np.float32)
        corrected += .75 * provolone_underside[:, :, None] * np.maximum(base_tone - corrected, 0)
    if tuna_mask is not None:
        # The silver lid sits in the lower-right of this 1024px atlas. Add a
        # smooth fill opposite its baked highlight to retain the stamped rings.
        lid_area = np.s_[549:637, 886:971]
        y, x = np.ogrid[549:637, 886:971]
        x, y = x + .5 - 928.3, y + .5 - 592.4
        disk = np.clip((37 - np.hypot(x, y)) / 8, 0, 1)
        shade = np.clip((9 - .78 * x - .62 * y) / 33, 0, 1)
        lift = 19 * disk * shade * tuna_mask[lid_area]
        corrected[lid_area] += lift[:, :, None]
    if fig_underside is not None:
        # Lighten the purple skin around the base while retaining the darker
        # blossom scar and the natural skin ridges.
        base = fig_underside > 0
        skin = corrected[base]
        red, green, blue = skin.T
        purple = np.clip((np.minimum(red, blue) - green) / 25, 0, 1)
        peak = skin.max(axis=1)
        scar_fade = np.clip((peak - 67) / 24, 0, 1)
        lift = .7 * fig_underside[base] * purple * scar_fade * np.maximum(126 - peak, 0)
        corrected[base] = skin * (1 + lift / np.maximum(peak, 1))[:, None]
    if kiwi_mask is not None:
        # The peel unwrap repeats along this seam. Blend in the corresponding
        # patch from a clean section to keep the skin grain continuous.
        peel_area = np.s_[164:242, 828:885]
        peel = corrected[peel_area]
        clean_area = np.s_[93:171, 828:885]
        clean_peel = corrected[clean_area]
        y, x = np.ogrid[164:242, 828:885]
        fade = np.clip((x - 829) / 15, 0, 1)
        fade = fade * np.clip(np.minimum(y - 172, 237 - y) / 11, 0, 1)
        fade *= kiwi_mask[peel_area] & kiwi_mask[clean_area]
        peel += fade[:, :, None] * (clean_peel - peel)
    if passion_underside is not None:
        # Blend the dark center into the surrounding purple rind. The pale
        # freckles and exposed pulp fall outside the color and normal masks.
        base = passion_underside > 0
        rind = corrected[base]
        red, green, blue = rind.T
        purple = np.clip((np.minimum(red, blue) - green - 8) / 22, 0, 1)
        lift = .9 * passion_underside[base] * purple * np.maximum(145 - red, 0)
        corrected[base] = rind * (1 + lift / np.maximum(red, 1))[:, None]
    if macaron_mask is not None:
        # The mint shell's bottom spans this atlas strip. Fade the correction
        # away before the textured foot and leave the filling outside the strip.
        shell_area = np.s_[732:1019, 778:836]
        shell = corrected[shell_area]
        red, green, _ = shell.transpose(2, 0, 1)
        mint = np.clip((green - red - 10) / 12, 0, 1)
        edge = np.clip((np.arange(778, 836) + .5 - 778) / 12, 0, 1)
        weight = .96 * mint * edge * macaron_mask[shell_area]
        shell_tone = np.array([170, 240, 192], dtype=np.float32)
        shell += weight[:, :, None] * np.maximum(shell_tone - shell, 0)
    if swiss_roll_mask is not None:
        # The dark band and pores are baked into the underside of the sponge.
        # Fade toward the nearby brown sponge tone, away from both cream swirls.
        sponge_area = np.s_[913:994, 746:906]
        sponge = corrected[sponge_area]
        y = np.arange(913, 994)[:, None]
        band = np.clip(np.minimum(y - 920, 988 - y) / 18, 0, 1)
        weight = .84 * band * swiss_roll_mask[sponge_area]
        sponge_tone = np.array([137, 73, 41], dtype=np.float32)
        sponge += weight[:, :, None] * np.maximum(sponge_tone - sponge, 0)
    if avocado_mask is not None:
        # Lift the broad bruise on the rind's UV island, using the color of
        # the surrounding rind as a baseline and preserving the fine grain.
        rind_area = np.s_[132:243, 24:202]
        rind = corrected[rind_area]
        mask = avocado_mask[rind_area]
        blur = ImageFilter.GaussianBlur(5)
        coverage = np.asarray(Image.fromarray(mask.astype(np.uint8) * 255).filter(blur)) / 255
        rind_pixels = np.rint(np.clip(rind, 0, 255)).astype(np.uint8)
        softened = np.asarray(Image.fromarray(rind_pixels * mask[:, :, None]).filter(blur))
        softened = softened / np.maximum(coverage[:, :, None], .1)
        y, x = np.ogrid[132:243, 24:202]
        distance = np.hypot((x - 112) / 77, (y - 188) / 45)
        fade = np.clip((1 - distance) / .24, 0, 1) * mask
        blend = np.clip((y - 150) / 76, 0, 1)[:, :, None]
        rind_tone = np.array([88, 129, 51], dtype=np.float32) + blend * [16, 24, 9]
        rind += .94 * fade[:, :, None] * np.maximum(rind_tone - softened, 0)
    pixels[:, :, :3] = np.rint(np.clip(corrected, 0, 255)).astype(np.uint8)
    output = BytesIO()
    Image.fromarray(pixels).save(output, format='PNG')
    return output.getvalue()

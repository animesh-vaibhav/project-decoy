"""Terrain-aware waypoint validation, obstacle-detour routing, and patrol/survey planning.

All horizontal coordinates are bounded inside [-MAP_BOUND_XY, +MAP_BOUND_XY] (+/-26 m)
and all vertical depths respect local seabed bathymetry + hull/DVL keel clearance.
"""

from __future__ import annotations

import numpy as np

from ..configuration.parameters import (
    COASTAL_ROCKS,
    DEEP_ROCKS,
    MAP_BOUND_XY,
    NORMAL_ROCKS,
)


def get_active_obstacles(
    seabed_depth_m: float,
    z_m: float,
) -> tuple[tuple[float, float, float], ...]:
    """Return active seabed obstacle landmarks (N, E, radius_m) for the scene depth envelope."""
    if seabed_depth_m <= 18.0:
        return COASTAL_ROCKS
    if seabed_depth_m <= 95.0:
        return NORMAL_ROCKS if z_m >= (seabed_depth_m - 12.0) else ()
    return DEEP_ROCKS if z_m >= (seabed_depth_m - 14.0) else ()


def evaluate_seabed_depth(
    n: float,
    e: float,
    seabed_depth_m: float,
    terrain_mode: str = "flat",
    terrain_slope_n: float = 0.0,
    terrain_slope_e: float = 0.0,
) -> float:
    """Compute local seabed depth D_seabed(N, E) in meters for flat, sloping, or uneven terrain."""
    base = float(seabed_depth_m)
    if terrain_mode == "sloping":
        d = base + terrain_slope_n * n + terrain_slope_e * e
    elif terrain_mode == "uneven":
        d = base - 1.15 * np.sin(0.18 * n) * np.cos(0.16 * e) - 0.65 * np.sin(0.34 * n + 0.28 * e)
    else:
        d = base
    return float(np.clip(d, 2.2, 260.0))


def get_safe_depth_bounds(
    n: float,
    e: float,
    seabed_depth_m: float,
    terrain_mode: str = "flat",
    terrain_slope_n: float = 0.0,
    terrain_slope_e: float = 0.0,
    enforce_surface_margin: bool = False,
) -> tuple[float, float]:
    """Compute [min_safe_z, max_safe_z] honoring hull+DVL keel clearance and surface headroom."""
    local_seabed = evaluate_seabed_depth(n, e, seabed_depth_m, terrain_mode, terrain_slope_n, terrain_slope_e)
    safe_clearance = 1.25 if local_seabed >= 4.5 else max(0.65, 0.28 * local_seabed)
    min_z = 0.55 if (enforce_surface_margin and local_seabed >= 3.0) else (0.16 if enforce_surface_margin else 0.05)
    max_z = max(min_z + 0.20, local_seabed - safe_clearance)
    return float(min_z), float(max_z)


def plan_safe_waypoint(
    n: float,
    e: float,
    z: float,
    seabed_depth_m: float,
    terrain_mode: str = "flat",
    terrain_slope_n: float = 0.0,
    terrain_slope_e: float = 0.0,
    is_path_mode: bool = False,
) -> tuple[list[float], bool]:
    """Adjust waypoint depth and obstacle clearance; returns ([n, e, z], was_clamped)."""
    nx, ny, nz = float(n), float(e), float(z)
    clamped = False
    obstacles = get_active_obstacles(seabed_depth_m, nz)
    for rx, ry, rad in obstacles:
        dx, dy = nx - rx, ny - ry
        d_r = float(np.hypot(dx, dy))
        if d_r < rad + 1.15:
            push = rad + 1.25
            ang = float(np.arctan2(dy, dx)) if d_r > 1e-3 else 0.0
            nx = rx + push * float(np.cos(ang))
            ny = ry + push * float(np.sin(ang))
            clamped = True

    min_z, max_z = get_safe_depth_bounds(
        nx, ny, seabed_depth_m, terrain_mode, terrain_slope_n, terrain_slope_e, enforce_surface_margin=is_path_mode
    )
    if is_path_mode and nz > max_z - 0.10:
        nz = float(np.clip(0.48 * evaluate_seabed_depth(nx, ny, seabed_depth_m, terrain_mode, terrain_slope_n, terrain_slope_e), min_z, max_z))
        clamped = True
    elif nz > max_z and (is_path_mode or seabed_depth_m <= 18.0):
        nz = max_z
        clamped = True
    elif nz < min_z and is_path_mode:
        nz = min_z
        clamped = True
    return [nx, ny, nz], clamped


def generate_path_waypoints(path_mode: str, anchor_x: float, anchor_y: float, depth_z: float) -> list[list[float]]:
    """Generate bounded Patrol (closed loop) or Survey (lawnmower) waypoints inside +/-26 m."""
    if path_mode == "patrol":
        cx = float(np.clip(anchor_x, -21.0, 13.0))
        cy = float(np.clip(anchor_y, -17.0, 17.0))
        z = float(depth_z)
        return [
            [cx + 12.0, cy - 8.0, z],
            [cx + 12.0, cy + 8.0, z],
            [cx - 4.0, cy + 8.0, z],
            [cx - 4.0, cy - 8.0, z],
        ]
    if path_mode == "survey":
        cx = float(np.clip(anchor_x, -23.0, 15.0))
        cy = float(np.clip(anchor_y, -17.0, 17.0))
        z = float(depth_z)
        return [
            [cx + 10.0, cy - 8.0, z],
            [cx + 10.0, cy + 8.0, z],
            [cx + 4.0, cy + 8.0, z],
            [cx + 4.0, cy - 8.0, z],
            [cx - 2.0, cy - 8.0, z],
            [cx - 2.0, cy + 8.0, z],
        ]
    return []


def segment_detours(
    p0: list[float],
    p1: list[float],
    seabed_depth_m: float,
    terrain_mode: str,
    terrain_slope_n: float,
    terrain_slope_e: float,
) -> tuple[list[list[float]], bool]:
    """Insert ordered smooth detour waypoints around any obstacle intersecting p0 -> p1."""
    obstacles = get_active_obstacles(seabed_depth_m, 0.5 * (p0[2] + p1[2]))
    if not obstacles:
        return [], False
    vx, vy = p1[0] - p0[0], p1[1] - p0[1]
    seg_sq = vx * vx + vy * vy
    if seg_sq < 1.0:
        return [], False
    seg_len = float(np.sqrt(seg_sq))
    nx_perp, ny_perp = -vy / seg_len, vx / seg_len
    hits: list[tuple[float, list[float]]] = []
    any_clamped = False
    for rx, ry, rad in obstacles:
        t = float(np.clip(((rx - p0[0]) * vx + (ry - p0[1]) * vy) / seg_sq, 0.0, 1.0))
        cx_seg, cy_seg = p0[0] + t * vx, p0[1] + t * vy
        dx, dy = cx_seg - rx, cy_seg - ry
        dist = float(np.hypot(dx, dy))
        clr = rad + 2.15
        if 0.03 < t < 0.97 and dist < clr:
            if dist > 0.12:
                ux, uy = dx / dist, dy / dist
            else:
                side = 1.0 if ((rx - p0[0]) * ny_perp - (ry - p0[1]) * nx_perp) <= 0.0 else -1.0
                ux, uy = side * nx_perp, side * ny_perp
            det_x = float(np.clip(rx + (clr + 0.55) * ux, -MAP_BOUND_XY, MAP_BOUND_XY))
            det_y = float(np.clip(ry + (clr + 0.55) * uy, -MAP_BOUND_XY, MAP_BOUND_XY))
            wp, c = plan_safe_waypoint(
                det_x, det_y, 0.5 * (p0[2] + p1[2]),
                seabed_depth_m, terrain_mode, terrain_slope_n, terrain_slope_e, is_path_mode=True,
            )
            any_clamped = any_clamped or c
            hits.append((t, wp))
    hits.sort(key=lambda item: item[0])
    return [h[1] for h in hits], any_clamped


def plan_path_sequence(
    raw_wps: list[list[float]],
    path_mode: str,
    seabed_depth_m: float,
    terrain_mode: str,
    terrain_slope_n: float,
    terrain_slope_e: float,
    start_xy: tuple[float, float] | None = None,
) -> tuple[list[list[float]], bool]:
    """Validate waypoints against bathymetry and insert smooth obstacle detours."""
    safe_nodes: list[list[float]] = []
    any_clamped = False
    for wp in raw_wps:
        s_wp, c = plan_safe_waypoint(
            wp[0], wp[1], wp[2], seabed_depth_m, terrain_mode, terrain_slope_n, terrain_slope_e, is_path_mode=True
        )
        safe_nodes.append(s_wp)
        any_clamped = any_clamped or c

    if len(safe_nodes) < 2:
        return safe_nodes, any_clamped

    routed: list[list[float]] = []
    if start_xy is not None:
        entry_p0 = [float(start_xy[0]), float(start_xy[1]), safe_nodes[0][2]]
        det, c = segment_detours(entry_p0, safe_nodes[0], seabed_depth_m, terrain_mode, terrain_slope_n, terrain_slope_e)
        any_clamped = any_clamped or c
        routed.extend(det)

    n_nodes = len(safe_nodes)
    for i in range(n_nodes):
        p0 = safe_nodes[i]
        routed.append(p0)
        if i == n_nodes - 1 and path_mode != "patrol":
            continue
        p1 = safe_nodes[(i + 1) % n_nodes]
        det, c = segment_detours(p0, p1, seabed_depth_m, terrain_mode, terrain_slope_n, terrain_slope_e)
        any_clamped = any_clamped or c
        routed.extend(det)
    return routed, any_clamped

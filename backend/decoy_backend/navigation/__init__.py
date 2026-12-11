"""Bathymetry-safe waypoint planning, obstacle detours, patrol/survey routing, and ILOS guidance."""

from .guidance_planner import (
    evaluate_seabed_depth,
    generate_path_waypoints,
    get_active_obstacles,
    get_safe_depth_bounds,
    plan_path_sequence,
    plan_safe_waypoint,
    segment_detours,
)

__all__ = [
    "evaluate_seabed_depth",
    "generate_path_waypoints",
    "get_active_obstacles",
    "get_safe_depth_bounds",
    "plan_path_sequence",
    "plan_safe_waypoint",
    "segment_detours",
]

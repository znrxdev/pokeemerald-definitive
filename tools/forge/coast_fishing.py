"""Attach the Old Rod slots from an explicitly supplied encounter archive."""
from local_encounters import encounter_tables


COAST = ("MAP_ROUTE104", "MAP_ROUTE105", "MAP_ROUTE106", "MAP_DEWFORD_TOWN")


def add_fishing(project, archive, map_ids=COAST):
    selected = [field for field in project["maps"] if field["id"] in map_ids]
    report = encounter_tables(archive, [field["id"] for field in selected], "oldRod")
    if any(table["method"] == "oldRod" for field in selected for table in field.get("encounters") or []):
        raise ValueError("A selected map already has an Old Rod table")
    for field in selected:
        field["encounters"] = [*(field.get("encounters") or []), report["maps"][field["id"]]]
    return report

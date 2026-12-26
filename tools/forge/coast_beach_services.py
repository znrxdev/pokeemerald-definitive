"""Bind the supported, verified shoreline pickups without placing actors."""
from coast_cave import give, mark

HIDDEN_ITEMS = {
    "FLAG_HIDDEN_ITEM_ROUTE_109_REVIVE": ("ITEM_REVIVE", 33, "Revive", "route109-hidden-revive"),
    "FLAG_HIDDEN_ITEM_ROUTE_109_GREAT_BALL": ("ITEM_GREAT_BALL", 2, "Great Ball", "route109-hidden-great-ball"),
    "FLAG_HIDDEN_ITEM_ROUTE_109_ETHER": ("ITEM_ETHER", 49, "Ether", "route109-hidden-ether"),
}


def add_hidden_items(field, header):
    selected = {}
    for item in header["bg_events"]:
        if item.get("type") != "hidden_item" or item.get("flag") not in HIDDEN_ITEMS:
            continue
        symbol, number, label, identity = HIDDEN_ITEMS[item["flag"]]
        index = item["y"] * field["width"] + item["x"]
        elevation = field["elevations"][index] if field.get("elevations") else 3
        if item["item"] != symbol or elevation != item["elevation"] or identity in selected:
            raise ValueError("Review changed hidden-item source: " + item["flag"])
        selected[identity] = dict(id=identity, at=dict(x=item["x"], y=item["y"]), event=identity,
                                  hideWhenFlag=identity, detectableHiddenItem=True)
        field["events"].append(dict(id=identity, actions=[*give(number, label), mark(identity)]))
    if len(selected) != len(HIDDEN_ITEMS):
        raise ValueError("The reviewed shoreline hidden-item references changed")
    field.setdefault("interactPoints", []).extend(selected.values())

# Brother Mode

Brother Mode applies a user-selected transfer schedule. Its controls must expose the time before the brother reaches the room, the shouting duration, the return-to-room duration, and how long the mad period lasts. These values define the full-speed grace period and when a speed cap begins.

The user can set an immediate byte budget, schedule the remaining transfer for later, choose a speed cap, and configure recurring scheduled speed limits. A separate small-file threshold exempts downloads below the chosen size. The interface must show the active limits and the next scheduled change in plain terms.

Canceling a download never silently requeues it. Deferral preserves the exact source and destination and reports the retained partial byte count. An unknown file size cannot qualify for the small-file exemption until the size is known.

The WPF source contains an editable Brother Mode settings dialog and local persistence for its schedule. A successful source build was recorded, but runtime behavior and persistence across restart have not been exercised.

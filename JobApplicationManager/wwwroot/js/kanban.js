// Kanban drag & drop.
//
// The hard part is that SortableJS mutates the DOM that Blazor's renderer owns.
// If we let that mutation stand, Blazor's next diff references nodes that moved
// and the circuit throws — which kills interactivity for the whole board.
//
// Fix: on drop we synchronously put the dragged card back exactly where it
// started, so from Blazor's point of view the DOM never changed. Then we tell
// Blazor the new status; it re-renders the board from authoritative server
// state and the card lands in the right column.
window.initKanban = function (dotNetRef) {
    document.querySelectorAll('.kanban-column-body').forEach(function (col) {
        if (col._sortable) {
            col._sortable.destroy();
        }
        col._sortable = new Sortable(col, {
            group: 'kanban',
            sort: false, // order comes from server state; no in-column preview shuffle
            animation: 0,
            ghostClass: 'kanban-ghost',
            dragClass: 'kanban-dragging',
            chosenClass: 'kanban-chosen',
            forceFallback: true,
            onMove: function (evt) {
                // Highlight the destination column instead of shuffling cards
                document.querySelectorAll('.kanban-drop-target')
                    .forEach(function (c) { c.classList.remove('kanban-drop-target'); });
                if (evt.to !== evt.from) {
                    evt.to.classList.add('kanban-drop-target');
                }
            },
            onEnd: function (evt) {
                document.querySelectorAll('.kanban-drop-target')
                    .forEach(function (c) { c.classList.remove('kanban-drop-target'); });
                var id = parseInt(evt.item.dataset.id, 10);
                var fromStatus = evt.from.dataset.status;
                var toStatus = evt.to.dataset.status;

                // Restore the pre-drag DOM before Blazor sees it. Reinsert at the
                // original index within the original column (append if it was last).
                var refNode = evt.from.children[evt.oldIndex] || null;
                evt.from.insertBefore(evt.item, refNode);

                if (!isNaN(id) && fromStatus !== toStatus) {
                    dotNetRef.invokeMethodAsync('OnCardMoved', id, parseInt(toStatus, 10));
                }
            }
        });
    });
};

window.disposeKanban = function () {
    document.querySelectorAll('.kanban-column-body').forEach(function (col) {
        if (col._sortable) {
            col._sortable.destroy();
            col._sortable = null;
        }
    });
};

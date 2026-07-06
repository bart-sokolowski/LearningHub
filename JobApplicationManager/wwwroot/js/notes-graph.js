// Knowledge graph of notes (Cytoscape). Nodes = notes (colored by category,
// sized by link count), edges = LinkedNote rows. Tap a node to open the note.
window.initNotesGraph = function (elementId, nodes, edges) {
    var el = document.getElementById(elementId);
    if (!el || typeof cytoscape === 'undefined') return;

    if (window._notesGraph) {
        window._notesGraph.destroy();
        window._notesGraph = null;
    }

    window._notesGraph = cytoscape({
        container: el,
        elements: nodes.concat(edges),
        style: [
            {
                selector: 'node',
                style: {
                    'label': 'data(label)',
                    'background-color': 'data(color)',
                    'width': 'data(size)',
                    'height': 'data(size)',
                    'font-size': '11px',
                    'color': getComputedStyle(document.documentElement).getPropertyValue('--gray-700').trim() || '#555',
                    'text-valign': 'bottom',
                    'text-margin-y': 6,
                    'text-wrap': 'ellipsis',
                    'text-max-width': '110px'
                }
            },
            {
                selector: 'edge',
                style: {
                    'width': 1.5,
                    'line-color': '#c8b9a6',
                    'curve-style': 'bezier',
                    'opacity': 0.7
                }
            }
        ],
        layout: { name: 'cose', animate: false, padding: 40 },
        wheelSensitivity: 0.2
    });

    window._notesGraph.on('tap', 'node', function (evt) {
        window.location.href = '/notes/' + evt.target.id();
    });
};

window.disposeNotesGraph = function () {
    if (window._notesGraph) {
        window._notesGraph.destroy();
        window._notesGraph = null;
    }
};

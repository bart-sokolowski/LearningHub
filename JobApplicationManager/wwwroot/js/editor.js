// Quill rich text editor interop
window.richEditors = window.richEditors || {};

window.initRichEditor = function (elementId, initialHtml, placeholder, linkableNotes) {
    var el = document.getElementById(elementId);
    if (!el) return;

    if (window.richEditors[elementId]) {
        delete window.richEditors[elementId];
    }

    var quill = new Quill(el, {
        theme: 'snow',
        placeholder: placeholder || 'Write something...',
        modules: {
            toolbar: [
                [{ header: [1, 2, 3, false] }],
                ['bold', 'italic', 'underline', 'strike'],
                [{ color: [] }, { background: [] }],
                [{ list: 'ordered' }, { list: 'bullet' }, { list: 'check' }],
                ['blockquote', 'code-block', 'link'],
                ['clean']
            ]
        }
    });

    if (initialHtml) {
        quill.clipboard.dangerouslyPasteHTML(initialHtml);
    }

    if (linkableNotes && linkableNotes.length) {
        setupWikiLinks(quill, el.parentElement, linkableNotes);
    }

    window.richEditors[elementId] = quill;
};

// Type "[[" to link another note: shows a title autocomplete, inserting a
// normal Quill link to /notes/{id}. The server parses these hrefs on save
// and creates the LinkedNote rows — links in text ARE the graph edges.
function setupWikiLinks(quill, container, notes) {
    var dropdown = null;

    function close() {
        if (dropdown) { dropdown.remove(); dropdown = null; }
    }

    quill.on('text-change', function (delta, oldDelta, source) {
        if (source !== 'user') return;
        var sel = quill.getSelection();
        if (!sel) { close(); return; }

        var lookBehind = Math.min(60, sel.index);
        var textBefore = quill.getText(sel.index - lookBehind, lookBehind);
        var m = textBefore.match(/\[\[([^\[\]\n]*)$/);
        if (!m) { close(); return; }

        var query = m[1].toLowerCase();
        var matches = notes.filter(function (n) {
            return n.title.toLowerCase().indexOf(query) !== -1;
        }).slice(0, 6);
        close();
        if (!matches.length) return;

        dropdown = document.createElement('div');
        dropdown.className = 'wikilink-dropdown';
        matches.forEach(function (n) {
            var item = document.createElement('button');
            item.type = 'button';
            item.className = 'wikilink-item';
            item.textContent = n.title;
            item.addEventListener('mousedown', function (e) {
                e.preventDefault();
                var start = sel.index - m[1].length - 2;
                quill.deleteText(start, m[1].length + 2, 'user');
                quill.insertText(start, n.title, 'link', '/notes/' + n.id, 'user');
                quill.insertText(start + n.title.length, ' ', 'link', false, 'user');
                quill.setSelection(start + n.title.length + 1, 0);
                close();
            });
            dropdown.appendChild(item);
        });

        var bounds = quill.getBounds(sel.index);
        container.style.position = 'relative';
        dropdown.style.left = Math.max(0, bounds.left) + 'px';
        dropdown.style.top = (bounds.bottom + 48) + 'px'; // below toolbar offset
        container.appendChild(dropdown);
    });

    quill.root.addEventListener('blur', function () {
        setTimeout(close, 200);
    });
}

window.getRichEditorHtml = function (elementId) {
    var quill = window.richEditors[elementId];
    if (!quill) return '';
    var html = quill.getSemanticHTML ? quill.getSemanticHTML() : quill.root.innerHTML;
    return html;
};

window.setRichEditorHtml = function (elementId, html) {
    var quill = window.richEditors[elementId];
    if (!quill) return;
    quill.clipboard.dangerouslyPasteHTML(html);
};

window.disposeRichEditor = function (elementId) {
    delete window.richEditors[elementId];
};

// Quill rich text editor interop
window.richEditors = window.richEditors || {};

window.initRichEditor = function (elementId, initialHtml, placeholder) {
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

    window.richEditors[elementId] = quill;
};

window.getRichEditorHtml = function (elementId) {
    var quill = window.richEditors[elementId];
    if (!quill) return '';
    var html = quill.getSemanticHTML ? quill.getSemanticHTML() : quill.root.innerHTML;
    return html;
};

window.disposeRichEditor = function (elementId) {
    delete window.richEditors[elementId];
};

window.initTimelineSortable = function (dotNetHelper) {
    const timeline = document.getElementById('timeline-container');
    if (!timeline) return;

    // Destroy existing instance if any
    if (timeline.sortableInstance) {
        timeline.sortableInstance.destroy();
    }

    timeline.sortableInstance = new Sortable(timeline, {
        animation: 150,
        handle: '.timeline-drag-handle',
        ghostClass: 'timeline-ghost',
        chosenClass: 'timeline-chosen',
        dragClass: 'timeline-drag',
        onEnd: function (evt) {
            const itemIds = Array.from(timeline.querySelectorAll('.timeline-item'))
                .map(item => parseInt(item.dataset.id));
            dotNetHelper.invokeMethodAsync('UpdateOrder', itemIds);
        }
    });
};

window.disposeTimelineSortable = function () {
    const timeline = document.getElementById('timeline-container');
    if (timeline && timeline.sortableInstance) {
        timeline.sortableInstance.destroy();
        timeline.sortableInstance = null;
    }
};

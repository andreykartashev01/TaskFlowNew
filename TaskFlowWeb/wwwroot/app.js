const API_URL = '/api/tasks';

const tasksDiv = document.getElementById('tasks');
const form = document.getElementById('add-form');
const errorP = document.getElementById('error');

const STATUS_NAMES = { 0: 'Новая', 1: 'В работе', 2: 'Готово' };

async function loadTasks() {
    try {
        const response = await fetch(API_URL);
        if (!response.ok) throw new Error('Не удалось загрузить задачи');
        const tasks = await response.json();
        render(tasks);
    } catch (err) {
        showError(err.message);
    }
}

function render(tasks) {
    tasksDiv.innerHTML = '';
    for (const task of tasks) {
        const div = document.createElement('div');
        div.className = 'task' + (task.status === 2 ? ' done' : '');

        const info = document.createElement('div');
        const title = document.createElement('span');
        title.className = 'title';
        title.textContent = task.title;
        const status = document.createElement('span');
        status.className = 'status';
        status.textContent = STATUS_NAMES[task.status] ?? '—';
        info.append(title, ' ', status);

        if (task.dueDate) {
            const date = document.createElement('div');
            date.style.fontSize = '12px';
            date.style.color = '#777';
            date.textContent = 'до ' + new Date(task.dueDate).toLocaleString('ru-RU');
            info.appendChild(date);
        }

        const actions = document.createElement('div');
        actions.className = 'actions';

        if (task.status !== 2) {
            const btn = document.createElement('button');
            btn.textContent = task.status === 0 ? 'В работу' : 'Готово';
            btn.onclick = () => advanceStatus(task);
            actions.appendChild(btn);
        }

        const del = document.createElement('button');
        del.textContent = 'Удалить';
        del.className = 'danger';
        del.onclick = () => deleteTask(task.id);
        actions.appendChild(del);

        div.append(info, actions);
        tasksDiv.appendChild(div);
    }
}

async function createTask(title) {
    const response = await fetch(API_URL, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ title: title })
    });
    if (!response.ok) {
        const data = await response.json();
        throw new Error(data.message || 'Ошибка при создании');
    }
    await loadTasks();
}

async function advanceStatus(task) {
    const next = task.status === 0 ? 1 : 2;
    const response = await fetch(`${API_URL}/${task.id}`, {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
            id: task.id,
            title: task.title,
            description: task.description,
            status: next,
            dueDate: task.dueDate
        })
    });
    if (!response.ok) throw new Error('Не удалось обновить задачу');
    await loadTasks();
}

async function deleteTask(id) {
    const response = await fetch(`${API_URL}/${id}`, { method: 'DELETE' });
    if (!response.ok) throw new Error('Не удалось удалить задачу');
    await loadTasks();
}

function showError(message) {
    errorP.textContent = message;
}

form.addEventListener('submit', async (e) => {
    e.preventDefault();
    showError('');
    const titleInput = document.getElementById('title');
    try {
        await createTask(titleInput.value.trim());
        titleInput.value = '';
    } catch (err) {
        showError(err.message);
    }
});

loadTasks();

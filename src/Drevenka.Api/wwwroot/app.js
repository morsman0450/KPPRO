const main = document.querySelector('main');
const dialog = document.querySelector('dialog');
const menu = document.querySelector('#menu');
const toast = document.querySelector('#toast');
const pages = {
  prehled: 'Přehled', zasoby: 'Zásoby a produkty', objednavky: 'Objednávky',
  pohyby: 'Skladové pohyby', zakaznici: 'Zákazníci', obrat: 'Měsíční obrat'
};
const units = new Intl.NumberFormat('cs-CZ');
const crowns = new Intl.NumberFormat('cs-CZ', { style: 'currency', currency: 'CZK', maximumFractionDigits: 2 });
const timeZone = 'Europe/Prague';
const date = new Intl.DateTimeFormat('cs-CZ', { timeZone, dateStyle: 'medium' });
const dateTime = new Intl.DateTimeFormat('cs-CZ', { timeZone, dateStyle: 'short', timeStyle: 'short' });
const orderStates = { Pending: 'Přijata', Confirmed: 'Rezervována', Dispatched: 'Expedována', Cancelled: 'Stornována' };
const movements = {
  Receipt: ['Příjem', ''], Dispatch: ['Výdej', 'gold'], Transfer: ['Přesun', 'neutral'],
  InventorySurplus: ['Přebytek', ''], InventoryLoss: ['Manko', 'warn']
};
const escapeHtml = value => String(value ?? '').replace(/[&<>"']/g,
  character => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[character]);
const normalize = value => String(value ?? '').normalize('NFD').replace(/\p{Diacritic}/gu, '').toLowerCase();
const icon = name => `<i class="bi bi-${name}" aria-hidden="true"></i>`;
const number = value => units.format(value);
const money = value => crowns.format(value);
const warehouseName = name => name.includes('Hradec') ? 'Hradec Králové' : name.includes('Třebechovice') ? 'Třebechovice' : name;
const open = order => ['Pending', 'Confirmed'].includes(order.status);
const unlabelled = label => ({ label, mobile: '' });
let routeVersion = 0;
let toastTimer;
let busy = false;
let fieldSequence = 0;

async function api(path, method = 'GET', body) {
  const response = await fetch(`/api/${path}`, {
    method, headers: body == null ? undefined : { 'Content-Type': 'application/json' },
    body: body == null ? undefined : JSON.stringify(body)
  });
  if (!response.ok) {
    const error = await response.json().catch(() => ({}));
    const validation = Object.values(error.errors ?? {}).flat().join(' ');
    throw new Error(error.message || validation || `Požadavek se nepodařilo dokončit (${response.status}).`);
  }
  return response.status === 204 ? undefined : response.json();
}

function heading(title, copy, actions = '') {
  return `<div class="page-heading"><div><h1>${title}</h1><p>${copy}</p></div><div class="actions">${actions}</div></div>`;
}

function button(label, type, symbol, id = '', style = '') {
  return `<button type="button" class="button ${style}" data-action="${type}" data-id="${escapeHtml(id)}">${icon(symbol)}${label}</button>`;
}

function table(columns, rows, empty) {
  if (!rows.length) return `<p class="empty">${empty}</p>`;
  return `<div class="table-scroll"><table class="responsive"><thead><tr>${columns.map(column => {
    const definition = typeof column === 'string' ? { label: column } : column;
    return `<th scope="col" class="${definition.numeric ? 'numeric' : ''}">${definition.label}</th>`;
  }).join('')}</tr></thead><tbody>${rows.map(row => `<tr>${row.map((cell, index) => {
    const definition = typeof columns[index] === 'string' ? { label: columns[index] } : columns[index];
    return `<td data-label="${escapeHtml(definition.mobile ?? definition.label)}" class="${definition.numeric ? 'numeric' : ''}">${cell}</td>`;
  }).join('')}</tr>`).join('')}</tbody></table></div>`;
}

const numeric = label => ({ label, numeric: true });
const titleCell = (title, subtitle = '') => `<strong>${escapeHtml(title)}</strong>${subtitle ? `<span class="subtle">${escapeHtml(subtitle)}</span>` : ''}`;
const tag = (text, tone = '') => `<span class="tag ${tone}">${escapeHtml(text)}</span>`;
const status = order => tag(orderStates[order.status] ?? order.status, open(order) ? 'gold' : order.status === 'Cancelled' ? 'neutral' : '');
const link = (href, label) => `<a class="text-button" href="${href}">${label} ${icon('arrow-right')}</a>`;

function panel(title, body, { subtitle = '', action = '' } = {}) {
  return `<section class="panel"><div class="panel-head"><div><h2>${title}</h2>${subtitle ? `<p>${subtitle}</p>` : ''}</div>${action}</div>${body}</section>`;
}

function stat(href, value, label, symbol, tone = '') {
  return `<a class="stat ${tone}" href="${href}"><span class="stat-icon">${icon(symbol)}</span><strong>${value}</strong><small>${label}</small></a>`;
}

function showToast(message) {
  clearTimeout(toastTimer);
  toast.textContent = message;
  toast.hidden = false;
  toastTimer = setTimeout(() => { toast.hidden = true; }, 4800);
}

function movementRows(items, compact = false) {
  return items.map(item => {
    const [label, tone] = movements[item.movementType] ?? [item.movementType, ''];
    const locations = [item.sourceWarehouseName, item.targetWarehouseName].filter(Boolean).map(warehouseName);
    const timestamp = new Date(item.timestamp);
    const product = titleCell(item.productName ?? `Produkt #${item.productId}`, item.productSku);
    if (compact) return [product, tag(label, tone), escapeHtml(locations.join(' → ')), `${number(item.quantity)} ks`];
    return [product, tag(label, tone), escapeHtml(locations.join(' → ')), dateTime.format(timestamp),
      `${number(item.quantity)} ks`, `${escapeHtml(item.note)}${item.orderId == null ? '' : ` <button type="button" class="text-button" data-action="order-detail" data-id="${item.orderId}">#${item.orderId}</button>`}`];
  });
}

async function dashboard(root) {
  const [inventory, alerts, orders, locations, history] = await Promise.all([
    api('stock'), api('stock/low-stock-alerts'), api('orders'), api('stock/warehouses'), api('reports/movements')
  ]);
  const locationRows = locations.map(location => {
    const total = inventory.reduce((sum, item) => sum + (item.warehouseStocks.find(row => row.warehouseId === location.id)?.physicalQuantity ?? 0), 0);
    return `<li><span class="tile-icon">${icon('building')}</span><div><strong>${escapeHtml(warehouseName(location.name))}</strong><small class="subtle">${escapeHtml(location.address)}</small></div><strong>${number(total)} ks</strong></li>`;
  });
  const alertRows = alerts.slice(0, 5).map(item => [titleCell(item.name, item.sku), `${number(item.currentPhysicalStock)} ks`,
    `${number(item.minStockLevel)} ks`, tag(`+${number(item.recommendedReorderQuantity)} ks`, 'warn')]);
  const available = inventory.reduce((sum, item) => sum + item.totalAvailableQuantity, 0);
  root.innerHTML = `${heading('Přehled skladu', 'Zásoby, otevřené objednávky a poslední skladové pohyby.', button('Nová objednávka', 'order-new', 'plus', '', 'primary'))}
    <div class="stats">
      ${stat('#zasoby', number(inventory.length), 'Produktů v katalogu', 'box-seam')}
      ${stat('#zasoby', number(available), 'Volných kusů celkem', 'boxes')}
      ${stat('#zasoby?minimum=1', number(alerts.length), 'Produktů pod minimem', 'exclamation-triangle', 'warm')}
      ${stat('#objednavky?stav=otevrene', number(orders.filter(open).length), 'Otevřených objednávek', 'bag-check', 'gold')}
    </div>
    <div class="dashboard-grid">
      <div class="stack">
        ${panel('Zásoby k doplnění', table(['Produkt', numeric('Fyzicky'), numeric('Minimum'), numeric('Doobjednat')], alertRows, 'Všechny produkty jsou nad minimem nebo na něm.'),
          { subtitle: 'Doporučené množství pro doplnění na minimum.', action: link('#zasoby?minimum=1', 'Zobrazit zásoby') })}
        ${panel('Poslední skladové pohyby', table(['Produkt', 'Typ', 'Sklad', numeric('Množství')], movementRows(history.slice(0, 4), true), 'Zatím nejsou žádné pohyby.'),
          { action: link('#pohyby', 'Celá historie') })}
      </div>
      <div class="stack">
        ${panel('Sklady', `<div class="panel-body"><ul class="warehouse-rows">${locationRows.join('')}</ul></div>`, { subtitle: 'Fyzické množství v evidenci' })}
        ${panel('Skladové operace', `<div class="panel-body quick">
          ${button('Přijmout zboží', 'movement-receipt', 'arrow-down-left')}
          ${button('Přesunout mezi sklady', 'movement-transfer', 'arrow-left-right')}
          ${button('Zadat inventuru', 'movement-inventory', 'clipboard-check')}
        </div>`)}
      </div>
    </div>`;
}

async function inventoryPage(root, params) {
  const [catalog, inventory, locations] = await Promise.all([api('products'), api('stock'), api('stock/warehouses')]);
  const balances = new Map(inventory.map(item => [item.productId, item]));
  root.innerHTML = `${heading('Zásoby a produkty', 'Katalog, kategorie a množství dostupná k prodeji v jednotlivých skladech.',
    button('Nová kategorie', 'category-new', 'plus') + button('Nový produkt', 'product-new', 'plus', '', 'primary'))}
    <section class="panel"><div class="toolbar">
      <label>${icon('search')}<input type="search" id="product-search" placeholder="Název, SKU nebo kategorie" aria-label="Hledat produkt"></label>
      <label><input id="low-only" type="checkbox" ${params.get('minimum') === '1' ? 'checked' : ''}> Pod minimem</label>
      <span class="result-count subtle" aria-live="polite"></span>
    </div><div id="product-results"></div></section>`;
  const search = root.querySelector('#product-search');
  const low = root.querySelector('#low-only');
  const render = () => {
    const term = normalize(search.value.trim());
    const matching = catalog.filter(product => !low.checked || balances.get(product.id)?.isBelowMinStock)
      .filter(product => normalize([product.name, product.sku, ...product.categories.map(category => category.name)].join(' ')).includes(term));
    root.querySelector('.result-count').textContent = `Zobrazeno ${matching.length} z ${catalog.length}`;
    const columns = ['Produkt', 'Kategorie', ...locations.map(location => numeric(escapeHtml(warehouseName(location.name)))), numeric('Prodejní cena'), unlabelled('Akce')];
    const rows = matching.map(product => {
      const balance = balances.get(product.id);
      const stock = locations.map(location => {
        const row = balance?.warehouseStocks.find(item => item.warehouseId === location.id);
        return `<span><strong>${number(row?.availableQuantity ?? 0)} ks</strong><span class="subtle">Fyzicky ${number(row?.physicalQuantity ?? 0)} · rezerv. ${number(row?.reservedQuantity ?? 0)}</span></span>`;
      });
      return [`${titleCell(product.name, product.sku)}${balance?.isBelowMinStock ? tag('Pod minimem', 'warn') : ''}`,
        `<span>${product.categories.map(category => tag(category.name, 'neutral')).join('') || '—'}</span>`,
        ...stock, money(product.sellingPrice), button('Upravit', 'product-edit', 'pencil', product.id)];
    });
    root.querySelector('#product-results').innerHTML = table(columns, rows, 'Žádný produkt neodpovídá filtru.');
  };
  search.addEventListener('input', render);
  low.addEventListener('change', render);
  render();
}

async function ordersPage(root, params) {
  const orders = await api('orders');
  root.innerHTML = `${heading('Objednávky', 'Příjem, rezervace a expedice objednávek.', button('Nová objednávka', 'order-new', 'plus', '', 'primary'))}
    <section class="panel"><div class="toolbar"><label>Stav <select id="order-status">
      <option value="">Všechny objednávky</option><option value="otevrene">Otevřené</option>
      <option value="Dispatched">Expedované</option><option value="Cancelled">Stornované</option></select></label>
      <label>${icon('search')}<input type="search" id="order-search" aria-label="Hledat objednávku" placeholder="Číslo nebo zákazník"></label>
    </div><div id="order-results"></div></section>`;
  const filter = root.querySelector('#order-status');
  const search = root.querySelector('#order-search');
  filter.value = params.get('stav') || '';
  const render = () => {
    const rows = orders.filter(order => !filter.value || (filter.value === 'otevrene' ? open(order) : order.status === filter.value))
      .filter(order => normalize(`#${order.id} ${order.customerName}`).includes(normalize(search.value.trim())))
      .map(order => [titleCell(`#${order.id}`, order.customerName), date.format(new Date(order.createdAt)), status(order),
        money(order.totalAmount), button('Detail', 'order-detail', 'chevron-right', order.id)]);
    root.querySelector('#order-results').innerHTML = table(['Objednávka', 'Vytvořena', 'Stav', numeric('Celkem'), unlabelled('Akce')], rows, 'Žádná objednávka neodpovídá filtru.');
  };
  filter.addEventListener('change', render);
  search.addEventListener('input', render);
  render();
}

async function movementsPage(root) {
  const [products, locations, history] = await Promise.all([api('products'), api('stock/warehouses'), api('reports/movements')]);
  root.innerHTML = `${heading('Skladové pohyby', 'Deník příjmů, výdejů, přesunů a inventurních změn.',
    button('Inventura', 'movement-inventory', 'clipboard-check') + button('Přesun', 'movement-transfer', 'arrow-left-right') + button('Příjem', 'movement-receipt', 'plus', '', 'primary'))}
    <section class="panel"><div class="toolbar">
      <label>Produkt <select id="movement-product"><option value="">Všechny produkty</option>${productOptions(products)}</select></label>
      <label>Sklad <select id="movement-location"><option value="">Všechny sklady</option>${locationOptions(locations)}</select></label>
    </div><div id="movement-results"></div></section>`;
  const product = root.querySelector('#movement-product');
  const location = root.querySelector('#movement-location');
  const render = () => {
    const items = history.filter(item => (!product.value || item.productId === Number(product.value))
      && (!location.value || [item.sourceWarehouseId, item.targetWarehouseId].includes(Number(location.value))));
    root.querySelector('#movement-results').innerHTML = table(['Produkt', 'Typ', 'Sklad', 'Datum', numeric('Množství'), 'Důvod'],
      movementRows(items), 'Filtru neodpovídají žádné pohyby.');
  };
  product.addEventListener('change', render);
  location.addEventListener('change', render);
  render();
}

async function customersPage(root) {
  const customers = await api('customers');
  root.innerHTML = `${heading('Zákazníci', 'Kontaktní údaje zákazníků pro objednávky a reklamace.', button('Nový zákazník', 'customer-new', 'plus', '', 'primary'))}
    <section class="panel"><div class="toolbar"><label>${icon('search')}<input type="search" id="customer-search" aria-label="Hledat zákazníka" placeholder="Jméno nebo e-mail"></label></div>
    <div id="customer-results"></div></section>`;
  const search = root.querySelector('#customer-search');
  const render = () => {
    const query = normalize(search.value.trim());
    const rows = customers.filter(customer => normalize(`${customer.name} ${customer.email}`).includes(query)).map(customer => [
      titleCell(customer.name), escapeHtml(customer.email || '—'), escapeHtml(customer.phone || '—'), escapeHtml(customer.address || '—'),
      button('Upravit', 'customer-edit', 'pencil', customer.id)]);
    root.querySelector('#customer-results').innerHTML = table(['Zákazník', 'E-mail', 'Telefon', 'Adresa', unlabelled('Akce')], rows, 'Žádný zákazník neodpovídá hledání.');
  };
  search.addEventListener('input', render);
  render();
}

function currentMonth() {
  const parts = new Intl.DateTimeFormat('en-CA', { timeZone, month: '2-digit', year: 'numeric' }).formatToParts(new Date());
  const values = Object.fromEntries(parts.map(part => [part.type, part.value]));
  return `${values.year}-${values.month}`;
}

async function revenuePage(root) {
  root.innerHTML = `${heading('Měsíční obrat', 'Tržby a prodané kusy podle měsíce expedice a kategorie.')}
    <section class="panel"><div class="toolbar"><label>Měsíc <input id="report-month" type="month" min="0002-01" max="9998-12" value="${currentMonth()}" required></label></div>
    <div id="report-body" class="panel-body"></div></section>`;
  const monthInput = root.querySelector('#report-month');
  const output = root.querySelector('#report-body');
  const render = async () => {
    const selected = monthInput.value;
    if (!selected || !monthInput.validity.valid) return;
    const [year, month] = selected.split('-');
    output.innerHTML = '<p class="empty">Načítám obrat…</p>';
    try {
      const data = await api(`reports/monthly-revenue?year=${year}&month=${month}`);
      if (monthInput.value !== selected) return;
      const max = Math.max(1, ...data.categories.map(category => category.totalRevenue));
      const rows = data.categories.map(category => [titleCell(category.categoryName), number(category.totalItemsSold),
        money(category.totalRevenue), `<div class="report-track" aria-hidden="true"><span style="width:${100 * category.totalRevenue / max}%"></span></div>`]);
      output.innerHTML = `<div class="report-metrics"><div class="panel"><span class="subtle">Celkový obrat</span><strong>${money(data.totalMonthlyRevenue)}</strong></div>
        <div class="panel"><span class="subtle">Prodáno celkem</span><strong>${number(data.totalMonthlyItemsSold)} ks</strong></div></div>
        ${table(['Kategorie', numeric('Prodané kusy'), numeric('Obrat'), 'Porovnání'], rows, 'Pro tento měsíc nejsou žádné záznamy.')}
        <p class="subtle report-note">Položka ve více kategoriích se zobrazí v každé z nich. Do celkového obratu se započítá jen jednou.</p>`;
    } catch (error) {
      if (monthInput.value === selected) output.innerHTML = `<p class="error" role="alert">${escapeHtml(error.message)}</p>`;
    }
  };
  monthInput.addEventListener('change', render);
  await render();
}

function options(items, selected, label) {
  return items.map(item => `<option value="${item.id}" ${item.id === selected ? 'selected' : ''}>${escapeHtml(label(item))}</option>`).join('');
}
const productLabel = product => `${product.name} · ${product.sku}`;
const productOptions = (items, selected) => options(items, selected, productLabel);
const locationOptions = (items, selected) => options(items, selected, location => warehouseName(location.name));
function field(label, control, full = false) {
  const id = `form-field-${++fieldSequence}`;
  const labelledControl = control.replace(/^<(input|select|textarea)\b/, `<$1 id="${id}"`);
  return `<div class="field${full ? ' full' : ''}"><label for="${id}">${label}</label>${labelledControl}</div>`;
}
const input = (name, value, attributes = '') => `<input name="${name}" value="${escapeHtml(value)}" ${attributes}>`;
const textarea = (name, value, attributes = '') => `<textarea name="${name}" rows="3" ${attributes}>${escapeHtml(value)}</textarea>`;
const select = (name, choices, attributes = '') => `<select name="${name}" ${attributes}>${choices}</select>`;

function showDialog(title, body) {
  dialog.innerHTML = `<div class="dialog-head"><h2 id="dialog-title">${escapeHtml(title)}</h2>
    <button type="button" class="icon-button" data-action="close" aria-label="Zavřít">${icon('x')}</button></div><div class="dialog-body">${body}</div>`;
  if (!dialog.open) dialog.showModal();
}

function showForm(title, body, saveText, submit, message) {
  showDialog(title, `<form>${body}<p class="error" role="alert" hidden></p>
    <div class="dialog-actions"><button type="button" class="button" data-action="close">Zpět</button>
    <button type="submit" class="button primary">${escapeHtml(saveText)}</button></div></form>`);
  const form = dialog.querySelector('form');
  form.addEventListener('submit', event => {
    event.preventDefault();
    persist(() => submit(new FormData(form), form), message, form.querySelector('button[type="submit"]'));
  });
  return form;
}

async function persist(save, message, trigger) {
  if (busy) return;
  const errorOutput = dialog.querySelector('[role="alert"]');
  if (errorOutput) errorOutput.hidden = true;
  busy = true;
  if (trigger) trigger.disabled = true;
  try {
    await save();
    dialog.close();
    showToast(message);
    await renderRoute();
  } catch (error) {
    if (errorOutput) {
      errorOutput.textContent = error.message;
      errorOutput.hidden = false;
      errorOutput.scrollIntoView({ block: 'nearest' });
    } else showToast(error.message);
  } finally {
    busy = false;
    if (trigger) trigger.disabled = false;
  }
}

async function productForm(id) {
  const [categories, product] = await Promise.all([api('products/categories'), id ? api(`products/${id}`) : {}]);
  const selectedIds = product.categories?.map(category => category.categoryId) ?? [];
  const prices = 'type="number" min="0" max="9999999999.99" step="0.01" required';
  showForm(id ? 'Upravit produkt' : 'Nový produkt', `<div class="fields">
    ${field('Název', input('name', product.name, 'maxlength="200" required'))}
    ${field('SKU', input('sku', product.sku, 'maxlength="50" required'))}
    ${field('Popis', textarea('description', product.description), true)}
    ${field('Nákupní cena v Kč', input('purchasePrice', product.purchasePrice ?? 0, prices))}
    ${field('Prodejní cena v Kč', input('sellingPrice', product.sellingPrice ?? 0, prices))}
    ${field('Minimální zásoba v kusech', input('minStockLevel', product.minStockLevel ?? 0, 'type="number" min="0" max="2147483647" required'))}
    <fieldset><legend>Kategorie</legend>${categories.map(category => `<label><input type="checkbox" name="categoryId" value="${category.id}" ${selectedIds.includes(category.id) ? 'checked' : ''}>${escapeHtml(category.name)}</label>`).join('') || '<span class="subtle">Zatím nebyla vytvořena žádná kategorie.</span>'}</fieldset>
  </div>`, 'Uložit produkt', data => api(id ? `products/${id}` : 'products', id ? 'PUT' : 'POST', {
    name: data.get('name'), sku: data.get('sku'), description: data.get('description'),
    purchasePrice: Number(data.get('purchasePrice')), sellingPrice: Number(data.get('sellingPrice')),
    minStockLevel: Number(data.get('minStockLevel')), categoryIds: data.getAll('categoryId').map(Number)
  }), 'Produkt byl uložen.');
}

function categoryForm() {
  showForm('Nová kategorie', `<div class="fields">${field('Název kategorie', input('name', '', 'maxlength="100" required'), true)}
    ${field('Popis', textarea('description', ''), true)}</div>`, 'Uložit kategorii', data => api('products/categories', 'POST', Object.fromEntries(data)), 'Kategorie byla vytvořena.');
}

async function customerForm(id) {
  const customer = id ? await api(`customers/${id}`) : {};
  showForm(id ? 'Upravit zákazníka' : 'Nový zákazník', `<div class="fields">
    ${field('Jméno a příjmení', input('name', customer.name, 'maxlength="150" required'), true)}
    ${field('E-mail', input('email', customer.email, 'type="email" maxlength="150"'))}
    ${field('Telefon', input('phone', customer.phone, 'type="tel" maxlength="50"'))}
    ${field('Adresa', textarea('address', customer.address), true)}
  </div>`, 'Uložit zákazníka', data => api(id ? `customers/${id}` : 'customers', id ? 'PUT' : 'POST', Object.fromEntries(data)), 'Zákazník byl uložen.');
}

async function movementForm(type) {
  const [products, locations] = await Promise.all([api('products'), api('stock/warehouses')]);
  const activeLocations = locations.filter(location => location.isActive);
  const sites = locationOptions(activeLocations);
  const product = field('Produkt', select('productId', '<option value="">Vyberte produkt</option>' + productOptions(products), 'required'), true);
  const chooseLocation = '<option value="">Vyberte sklad</option>' + sites;
  const warehouse = field('Sklad', select('warehouseId', chooseLocation, 'required'));
  const amount = field(type === 'inventory' ? 'Napočteno kusů' : 'Množství v kusech',
    input('quantity', '', `type="number" min="${type === 'inventory' ? 0 : 1}" max="2147483647" required`));
  if (type === 'transfer') {
    showForm('Přesun mezi sklady', `<div class="fields">${product}
      ${field('Zdrojový sklad', select('sourceWarehouseId', chooseLocation, 'required'))}
      ${field('Cílový sklad', select('targetWarehouseId', chooseLocation, 'required'))}${amount}
      ${field('Poznámka', textarea('note', '', 'maxlength="500"'), true)}</div>`, 'Zapsat přesun', data => api('stock/transfer', 'POST', {
      productId: Number(data.get('productId')), sourceWarehouseId: Number(data.get('sourceWarehouseId')),
      targetWarehouseId: Number(data.get('targetWarehouseId')), quantity: Number(data.get('quantity')), note: data.get('note')
    }), 'Přesun byl zaevidován.');
    return;
  }
  const inventory = type === 'inventory';
  showForm(inventory ? 'Inventurní vyrovnání' : 'Příjem zboží', `<div class="fields">${product}${warehouse}${amount}
    ${field('Důvod', textarea('reason', '', 'maxlength="500" required'), true)}</div>`, inventory ? 'Zapsat inventuru' : 'Zapsat příjem', data => {
    const detail = { productId: Number(data.get('productId')), warehouseId: Number(data.get('warehouseId')) };
    return inventory ? api('stock/inventory-adjustment', 'POST', {
      ...detail, actualPhysicalQuantity: Number(data.get('quantity')), reason: data.get('reason')
    }) : api('stock/receipt', 'POST', { ...detail, quantity: Number(data.get('quantity')), note: data.get('reason') });
  }, inventory ? 'Inventura byla uložena.' : 'Příjem byl zaevidován.');
}

function orderSearchField(label, name, placeholder) {
  const attributes = `type="search" role="combobox" aria-autocomplete="list" aria-expanded="false"
    autocomplete="off" placeholder="${escapeHtml(placeholder)}" required`;
  return field(label, input(`${name}Search`, '', attributes) + input(name, '', 'type="hidden"'));
}

function orderSearchOptions(items, getDetails) {
  return items.map(item => {
    const { id, name } = item;
    const details = getDetails(item);
    const label = `${name} · ${details}`;
    return { id, name, details, label, searchText: normalize(label) };
  });
}

function enableOrderSearch(search, options, selectedId, noResultsMessage) {
  const field = search.parentElement;
  const selection = field.querySelector('[type="hidden"]');
  const popup = document.createElement('div');
  popup.className = 'order-search-popup';
  popup.hidden = true;
  popup.innerHTML = `<div id="${search.id}-results" role="listbox" aria-labelledby="${search.id}-label"></div>
    <p class="order-search-empty" role="status" hidden>${escapeHtml(noResultsMessage)}</p>`;
  field.querySelector('label').id = `${search.id}-label`;
  field.classList.add('order-search');
  field.append(popup);

  const list = popup.querySelector('[role="listbox"]');
  const empty = popup.querySelector('[role="status"]');
  search.setAttribute('aria-controls', list.id);
  let matches = [];
  let activeIndex = -1;

  function close() {
    popup.hidden = true;
    search.setAttribute('aria-expanded', 'false');
    search.removeAttribute('aria-activedescendant');
  }

  function choose(option) {
    search.value = option.label;
    selection.value = option.id;
    search.setCustomValidity('');
    close();
  }

  function showMatches() {
    const terms = selection.value ? [] : normalize(search.value).trim().split(/\s+/).filter(Boolean);
    matches = options.filter(option => terms.every(term => option.searchText.includes(term)));
    activeIndex = -1;
    search.removeAttribute('aria-activedescendant');
    list.innerHTML = matches.map((option, index) => `<div id="${list.id}-${index}" role="option"
      aria-selected="false" data-option-index="${index}">${titleCell(option.name, option.details)}</div>`).join('');
    empty.hidden = matches.length > 0;
    popup.scrollTop = 0;
    popup.hidden = false;
    search.setAttribute('aria-expanded', 'true');
  }

  const initialOption = options.find(option => option.id === selectedId);
  if (initialOption) choose(initialOption);

  search.addEventListener('focus', showMatches);
  search.addEventListener('click', () => { if (popup.hidden) showMatches(); });
  search.addEventListener('blur', close);
  search.addEventListener('input', () => {
    selection.value = '';
    search.setCustomValidity(search.value.trim() ? 'Vyberte položku z nabídky.' : '');
    showMatches();
  });
  search.addEventListener('keydown', event => {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      if (popup.hidden) showMatches();
      if (matches.length === 0) return;
      const direction = event.key === 'ArrowDown' ? 1 : -1;
      list.children[activeIndex]?.setAttribute('aria-selected', 'false');
      activeIndex = activeIndex === -1
        ? (direction === 1 ? 0 : matches.length - 1)
        : Math.max(0, Math.min(matches.length - 1, activeIndex + direction));
      const active = list.children[activeIndex];
      active.setAttribute('aria-selected', 'true');
      search.setAttribute('aria-activedescendant', active.id);
      active.scrollIntoView({ block: 'nearest' });
    } else if (event.key === 'Enter' && !popup.hidden) {
      event.preventDefault();
      if (activeIndex >= 0) choose(matches[activeIndex]);
      else if (matches.length === 1) choose(matches[0]);
    } else if (event.key === 'Escape' && !popup.hidden) {
      event.preventDefault();
      close();
    }
  });
  list.addEventListener('mousedown', event => event.preventDefault());
  list.addEventListener('click', event => {
    const option = event.target.closest('[data-option-index]');
    if (option) choose(matches[Number(option.dataset.optionIndex)]);
  });
}

async function orderForm(id) {
  const [customers, products, locations, order] = await Promise.all([
    api('customers'), api('products'), api('stock/warehouses'), id ? api(`orders/${id}`) : null
  ]);
  const activeLocations = locations.filter(location => location.isActive);
  const customerOptions = orderSearchOptions(customers, customer => customer.email || `#${customer.id}`);
  const productChoices = orderSearchOptions(products, product => product.sku);
  const form = showForm(order ? `Upravit objednávku #${id}` : 'Nová objednávka', `
    ${orderSearchField('Zákazník', 'customerId', 'Jméno nebo e-mail')}
    <div class="order-lines"></div><button type="button" class="button" id="add-order-line">${icon('plus')} Přidat položku</button>
    <p class="subtle">Přednost má Hradec, případný zbytek se rezervuje v druhém skladu. U položky lze zvolit jinou přednost.</p>`,
  order ? 'Uložit změny' : 'Vytvořit objednávku', (data, currentForm) => {
    const items = [...currentForm.querySelectorAll('.order-line')].map(row => ({
      productId: Number(row.querySelector('[name="productId"]').value),
      quantity: Number(row.querySelector('[name="quantity"]').value),
      preferredWarehouseId: Number(row.querySelector('[name="warehouseId"]').value) || null
    }));
    return api(order ? `orders/${id}` : 'orders', order ? 'PUT' : 'POST', { customerId: Number(data.get('customerId')), items });
  }, order ? 'Objednávka byla upravena.' : 'Objednávka byla vytvořena a zboží rezervováno.');
  enableOrderSearch(form.querySelector('[name="customerIdSearch"]'), customerOptions, order?.customerId,
    'Žádný zákazník neodpovídá hledání.');
  const container = form.querySelector('.order-lines');
  const addLine = (item = {}, focus = false) => {
    const row = document.createElement('div');
    row.className = 'order-line';
    row.innerHTML = `${orderSearchField('Produkt', 'productId', 'Název nebo SKU')}
      ${field('Kusů', input('quantity', item.quantity ?? 1, 'type="number" min="1" max="2147483647" required'))}
      ${field('Přednost skladu', select('warehouseId', '<option value="">Automaticky</option>' + locationOptions(activeLocations, item.warehouseId)))}
      <button type="button" class="icon-button" aria-label="Odebrat položku">${icon('x')}</button>`;
    container.append(row);
    const productSearch = row.querySelector('[name="productIdSearch"]');
    enableOrderSearch(productSearch, productChoices, item.productId, 'Žádný produkt neodpovídá hledání.');
    row.querySelector('button').addEventListener('click', () => {
      if (container.children.length === 1) return;
      row.remove();
      form.querySelector('#add-order-line').focus();
      container.querySelectorAll('button').forEach(button => { button.disabled = container.children.length === 1; });
    });
    container.querySelectorAll('button').forEach(button => { button.disabled = container.children.length === 1; });
    if (focus) productSearch.focus();
  };
  if (order) order.items.forEach(item => addLine(item));
  else addLine();
  form.querySelector('#add-order-line').addEventListener('click', () => addLine({}, true));
}

async function orderDetail(id) {
  const order = await api(`orders/${id}`);
  const rows = order.items.map(item => [titleCell(item.productName, item.sku), escapeHtml(warehouseName(item.warehouseName)),
    number(item.quantity), money(item.unitPrice), money(item.totalPrice)]);
  showDialog(`Objednávka #${id}`, `<div class="detail-meta">${titleCell(order.customerName)}${status(order)}
    <span class="subtle">${date.format(new Date(order.createdAt))}</span><strong>Celkem ${money(order.totalAmount)}</strong></div>
    <div class="detail-table">${table(['Položka', 'Sklad', numeric('Kusů'), numeric('Za kus'), numeric('Cena')], rows, 'Objednávka je bez položek.')}</div>
    <div class="dialog-actions">${open(order) ? button('Stornovat', 'order-cancel', 'x', id) + button('Upravit', 'order-edit', 'pencil', id)
      + button('Expedovat', 'order-dispatch', 'truck', id, 'primary') : button('Zavřít', 'close', 'x')}</div>`);
}

function orderTransition(id, dispatch) {
  const verb = dispatch ? 'Expedovat' : 'Stornovat';
  showForm(`${verb} objednávku #${id}?`, `<p>${dispatch ? 'Rezervované zboží se fyzicky odepíše a výdej se zapíše do deníku.'
    : 'Rezervované kusy se uvolní pro další objednávky.'}</p>`, verb, () => api(`orders/${id}/${dispatch ? 'dispatch' : 'cancel'}`, 'POST'),
  dispatch ? 'Objednávka byla expedována.' : 'Objednávka byla stornována.');
}

const views = { prehled: dashboard, zasoby: inventoryPage, objednavky: ordersPage, pohyby: movementsPage,
  zakaznici: customersPage, obrat: revenuePage };
const actions = {
  'product-new': () => productForm(), 'product-edit': productForm, 'category-new': categoryForm,
  'customer-new': () => customerForm(), 'customer-edit': customerForm, 'movement-receipt': () => movementForm('receipt'),
  'movement-transfer': () => movementForm('transfer'), 'movement-inventory': () => movementForm('inventory'),
  'order-new': () => orderForm(), 'order-edit': orderForm, 'order-detail': orderDetail,
  'order-cancel': id => orderTransition(id, false), 'order-dispatch': id => orderTransition(id, true),
  close: () => dialog.close(), refresh: () => renderRoute()
};

function setMenu(visible) {
  document.querySelector('#sidebar').classList.toggle('open', visible);
  menu.setAttribute('aria-expanded', String(visible));
  menu.setAttribute('aria-label', visible ? 'Zavřít navigaci' : 'Otevřít navigaci');
}

async function renderRoute() {
  const version = ++routeVersion;
  const [fragment, query] = location.hash.slice(1).split('?');
  const page = Object.hasOwn(views, fragment) ? fragment : 'prehled';
  document.querySelector('#breadcrumb').textContent = pages[page];
  document.title = `${pages[page]} · Dřevěnka`;
  document.querySelectorAll('.navigation a').forEach(anchor => {
    if (anchor.hash === `#${page}`) anchor.setAttribute('aria-current', 'page');
    else anchor.removeAttribute('aria-current');
  });
  const content = document.createElement('div');
  main.innerHTML = '<p class="empty" role="status">Načítám data…</p>';
  try {
    await views[page](content, new URLSearchParams(query));
    if (version === routeVersion) main.replaceChildren(content);
  } catch (error) {
    if (version === routeVersion) main.innerHTML = `${heading(pages[page], 'Data se nepodařilo načíst.')}
      <p class="error" role="alert">${escapeHtml(error.message)}</p>${button('Zkusit znovu', 'refresh', 'arrow-right')}`;
  }
}

menu.addEventListener('click', () => setMenu(menu.getAttribute('aria-expanded') !== 'true'));
document.querySelector('.navigation').addEventListener('click', event => { if (event.target.closest('a')) setMenu(false); });
window.addEventListener('hashchange', () => { setMenu(false); window.scrollTo(0, 0); renderRoute(); });
dialog.addEventListener('cancel', event => { if (busy) event.preventDefault(); });
document.addEventListener('click', async event => {
  const target = event.target.closest('[data-action]');
  if (!target || busy) return;
  try {
    await actions[target.dataset.action]?.(target.dataset.id);
  } catch (error) {
    showToast(error.message);
  }
});
renderRoute();

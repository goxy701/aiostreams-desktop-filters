function catalogServices(items) {
  if (!items) return items;
  const services = ['Netflix', 'HBO Max', 'Prime Video', 'Disney+', 'Apple TV+', 'Hulu', 'Paramount+', 'Peacock', 'Starz', 'MGM+'];
  const pairs = new Map();
  for (const item of items) {
    if (!['movies', 'tvshows'].includes(item.CollectionType)) continue;
    const name = (item.Name || '').replace(/ (Movies|TV|Shows|Series)$/i, '').replace(/^Disney Plus$/i, 'Disney+');
    const service = services.find(s => s.toLowerCase() === name.toLowerCase());
    if (!service) continue;
    const key = service + ':' + item.CollectionType;
    if (!pairs.has(key)) pairs.set(key, {...item, Name:service});
  }
  // Only clean up the original preset. Leave unrelated libraries alone.
  const rows = services.flatMap(s => ['movies','tvshows'].map(type => pairs.get(s + ':' + type))).filter(Boolean);
  return pairs.size >= 10 && items.some(i => i.Name === 'By Year') &&
    items.some(i => i.Name === 'Trending Movies') ? rows : items;
}

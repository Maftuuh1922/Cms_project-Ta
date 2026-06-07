// Content script to detect extension installation
document.documentElement.setAttribute('data-qe-tracker-installed', 'true');
console.log('InternHub QE Tracker extension detected.');

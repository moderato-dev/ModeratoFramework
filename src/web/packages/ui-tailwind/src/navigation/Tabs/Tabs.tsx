import type { TabsProps } from '@moderato-dev/ui-contracts';
import { Tab, TabList, TabPanel, Tabs as AriaTabs } from 'react-aria-components';
import styles from '../navigation.module.css';

/** React Aria Tabs: `tablist` with arrow keys, roving focus, panels linked by id. */
export function Tabs({ tabs, selectedId, onSelectionChange, testId, ...aria }: TabsProps) {
  return (
    <AriaTabs
      className={styles.tabs}
      {...(selectedId === undefined ? {} : { selectedKey: selectedId })}
      {...(onSelectionChange
        ? {
            onSelectionChange: (key) => {
              onSelectionChange(String(key));
            },
          }
        : {})}
      disabledKeys={tabs.filter((t) => t.isDisabled).map((t) => t.id)}
      data-testid={testId}
    >
      <TabList aria-label={aria['aria-label']} className={styles['tabs__list']}>
        {tabs.map((tab) => (
          <Tab key={tab.id} id={tab.id} className={styles['tabs__tab']}>
            {tab.label}
          </Tab>
        ))}
      </TabList>
      {tabs.map((tab) => (
        <TabPanel key={tab.id} id={tab.id} className={styles['tabs__panel']}>
          {tab.content}
        </TabPanel>
      ))}
    </AriaTabs>
  );
}

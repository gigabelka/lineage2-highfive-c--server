-- Operator script: removes characters that use a removed Kamael class (ids 123 to 136).
--
-- Run it against the C# copy only, never against the reference database l2jmobiush5.
-- Check first with: L2.Tools.DbInstaller check-kamael
--
-- Both statements carry a guard: when the current database is the reference, they match no rows.
-- Rows that depend on a deleted character in the other character_* tables are removed by the
-- server's start-up cleanup, so this script only touches the two tables that define the character.
--
-- Usage: mysql -u root l2jmobiush5_cs < sql/maintenance/kamael-remove-characters.sql

DELETE FROM character_subclasses
WHERE DATABASE() <> 'l2jmobiush5'
  AND (class_id BETWEEN 123 AND 136
       OR charId IN (SELECT charId FROM characters
                     WHERE classid BETWEEN 123 AND 136 OR base_class BETWEEN 123 AND 136));

DELETE FROM characters
WHERE DATABASE() <> 'l2jmobiush5'
  AND (classid BETWEEN 123 AND 136 OR base_class BETWEEN 123 AND 136);
